import { crc32, deflateSync } from 'node:zlib';

import { expect, test, type Page } from '@playwright/test';

import { pickDate } from './calendar';

import { confirmEmail, emailedLink } from './mail';

const admin = { email: process.env.E2E_ADMIN_EMAIL, password: process.env.E2E_ADMIN_PASSWORD };
const run = Date.now().toString(36);
const city = `Partnerville-${run}`;
const hotelName = `Regent ${run}`;
const password = `secret-${run}-passphrase`;

test('a partner lists a property, an admin approves it and a guest stays there', async ({ browser }) => {
  test.skip(!admin.email || !admin.password, 'Set E2E_ADMIN_EMAIL and E2E_ADMIN_PASSWORD of an admin account.');
  test.setTimeout(120_000);

  const partner = await (await browser.newContext()).newPage();
  const moderator = await (await browser.newContext()).newPage();
  const guest = await (await browser.newContext()).newPage();

  // The partner adds a property, which starts in review.
  await register(partner, 'Test Partner', `partner-${run}@example.com`);
  await confirmEmail(partner, `partner-${run}@example.com`);
  await partner.getByRole('link', { name: 'For partners' }).click();
  await partner.getByRole('link', { name: 'Add a property' }).click();
  await partner.getByLabel('Name').fill(hotelName);
  await partner.getByLabel('City').fill(city);
  await partner.getByLabel('Address').fill('2 Side street');
  await partner.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(partner).toHaveURL(/\/rooms$/);
  await expect(partner.getByText('In review', { exact: true })).toBeVisible();
  const rooms = partner.url();
  const property = rooms.replace(/\/rooms$/, '');

  // Only an admin sees moderation.
  await expectNoPage(partner, '/en/admin/moderation');

  await signIn(moderator, admin.email!, admin.password!);
  await moderator.getByRole('link', { name: 'Admin', exact: true }).click();
  const pending = moderator.getByRole('listitem').filter({ hasText: hotelName });
  await pending.getByRole('button', { name: 'Approve' }).click();
  await expect(pending).toHaveCount(0);

  // A room type and a room make it bookable; a refused form keeps what was typed.
  await partner.goto(rooms);
  const newType = partner.getByRole('region', { name: 'New room type' });
  await newType.getByLabel('Name').fill('Suite');
  await newType.getByLabel('Guests').fill('2');
  await newType.getByLabel('Base price').fill('0');
  await newType.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(newType.getByText('Enter a price from 0.01')).toBeVisible();
  await expect(newType.getByLabel('Name')).toHaveValue('Suite');
  await newType.getByLabel('Base price').fill('2000');
  await newType.getByRole('button', { name: 'Add', exact: true }).click();

  const suite = partner.getByRole('region', { name: 'Suite' });
  await suite.getByText('Add a room', { exact: true }).click();
  await suite.getByLabel('Room number').fill('7A');
  await suite.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(suite.getByText('Room 7A')).toBeVisible();

  // Tonight gets its own price.
  await partner.goto(`${property}/calendar`);
  const setPrice = partner.getByRole('region', { name: 'Set a price' });
  for (const field of ['First night', 'Last night']) {
    await setPrice.getByRole('button', { name: field }).click();
    await pickDate(partner, isoDate(0));
  }
  await setPrice.getByLabel('Price per night').fill('2500,50');
  await setPrice.getByRole('button', { name: 'Set price' }).click();
  await expect(setPrice.getByRole('status')).toHaveText('Saved');
  await expect(partner.locator(`[data-date="${isoDate(0)}"]`)).toContainText('2,500.5');

  // A photo reaches guests only after an admin has looked at it; the property stays published meanwhile.
  await partner.goto(`${property}/photos`);
  await partner.getByLabel('New photo').setInputFiles({ name: 'front.png', mimeType: 'image/png', buffer: picture() });
  await partner.getByRole('button', { name: 'Upload' }).click();
  await expect(partner.getByText('In review', { exact: true })).toBeVisible();
  await expectLoaded(partner, 'Photo 1');
  const publicPage = `/en/properties/${property.split('/').pop()}`;
  const photo = `${hotelName}, photo 1`;
  await guest.goto(publicPage);
  await expect(guest.getByRole('heading', { name: hotelName })).toBeVisible();
  await expect(guest.getByRole('img', { name: photo })).toHaveCount(0);

  await moderator.goto('/en/admin/photos');
  const queued = moderator.getByRole('listitem').filter({ hasText: hotelName });
  await queued.getByRole('button', { name: 'Approve' }).click();
  await expect(queued).toHaveCount(0);
  await guest.goto(publicPage);
  await expectLoaded(guest, photo);

  // The guest books that night and pays.
  await register(guest, 'Test Visitor', `visitor-${run}@example.com`);
  await guest.goto(`/en/search?city=${city}&checkIn=${isoDate(0)}&checkOut=${isoDate(1)}&guests=2`);
  await expect(guest.getByRole('article').filter({ hasText: hotelName }).locator('img')).toBeVisible();
  await guest.getByRole('link', { name: `View: ${hotelName}, Suite` }).click();
  await guest.getByRole('link', { name: 'Reserve' }).click();
  await guest.getByRole('button', { name: 'Book and continue' }).click();
  await guest.getByRole('button', { name: 'Pay (test mode)' }).click();
  await expect(guest.getByText('Confirmed', { exact: true })).toBeVisible();

  // Someone who is not in the team does not see the property's extranet.
  await expectNoPage(guest, `${property}/bookings`);

  // The partner checks the guest in and out.
  await partner.goto(`${property}/bookings`);
  const booking = partner.getByRole('listitem').filter({ hasText: 'Test Visitor' });
  await expect(booking).toContainText('2,500.5');
  await booking.getByRole('button', { name: 'Check in' }).click();
  await expect(booking.getByRole('button', { name: 'Check out' })).toBeVisible();
  await expect(booking).toContainText('Room 7A');
  await booking.getByRole('button', { name: 'Check out' }).click();
  await expect(booking.getByRole('button', { name: 'Check out' })).toHaveCount(0);

  // Nobody is added to a team: they get a link and accept it themselves.
  await partner.goto(`${property}/team`);
  const link = await invite(partner, `visitor-${run}@example.com`, 'Manager');
  const member = partner.getByRole('listitem').filter({ hasText: 'Test Visitor' });
  await expect(member).toHaveCount(0);

  // The link is useless to another account.
  await moderator.goto(link);
  await expect(moderator.getByText('This invitation cannot be used')).toBeVisible();

  // Signed out, the invited person signs in and comes back to the invitation. The token never reaches a server.
  const newcomer = await (await browser.newContext()).newPage();
  const requested: string[] = [];
  newcomer.on('request', (request) => requested.push(request.url()));
  await newcomer.goto(link);
  await newcomer.getByRole('main').getByRole('link', { name: 'Sign in' }).click();
  await newcomer.getByLabel('Email').fill(`visitor-${run}@example.com`);
  await newcomer.getByLabel('Password').fill(password);
  await newcomer.getByRole('main').getByRole('button', { name: 'Sign in' }).click();
  await expect(newcomer.getByRole('heading', { name: hotelName })).toBeVisible();
  expect(requested.filter((url) => url.includes(link.split('#token=')[1]))).toEqual([]);

  // The link and the account are not enough until the address is confirmed.
  await guest.goto(link);
  await guest.getByRole('button', { name: 'Accept' }).click();
  await expect(guest.getByText('Confirm your email address first')).toBeVisible();
  await confirmEmail(guest, `visitor-${run}@example.com`);
  // The invitation also came by email, with the same token.
  expect(await emailedLink(guest, `visitor-${run}@example.com`, 'invitations')).toContain(link.split('#token=')[1]);

  await guest.goto(link);
  await expect(guest.getByRole('heading', { name: hotelName })).toBeVisible();
  await guest.getByRole('button', { name: 'Accept' }).click();
  await expect(guest).toHaveURL(/\/bookings$/);
  await guest.goto(link);
  await expect(guest.getByText('This invitation cannot be used')).toBeVisible();

  // A manager works with bookings but not with the team.
  await guest.goto(`${property}/team`);
  await expect(guest.getByText('Only an owner of the property')).toBeVisible();

  await partner.reload();
  await expect(member).toContainText('Manager');
  await member.getByText('Remove', { exact: true }).click();
  await member.getByRole('button', { name: 'Yes, remove Test Visitor' }).click();
  await expect(member).toHaveCount(0);
  await expectNoPage(guest, `${property}/bookings`);

  // An owner who leaves the team is taken back to their list instead of a page they may no longer see.
  const ownerLink = await invite(partner, `visitor-${run}@example.com`, 'Owner');
  await guest.goto(ownerLink);
  await guest.getByRole('button', { name: 'Accept' }).click();
  await expect(guest).toHaveURL(/\/bookings$/);
  await partner.reload();
  const self = partner.getByRole('listitem').filter({ hasText: 'Test Partner' });
  await self.getByText('Remove', { exact: true }).click();
  await self.getByRole('button', { name: 'Yes, remove Test Partner' }).click();
  await expect(partner).toHaveURL(/\/en\/extranet$/);
  await expectNoPage(partner, `${property}/bookings`);

  // Suspending takes the property out of search.
  await moderator.goto('/en/admin/moderation?status=Active');
  const active = moderator.getByRole('listitem').filter({ hasText: hotelName });
  await active.getByText('Suspend', { exact: true }).click();
  await active.getByRole('button', { name: 'Yes, suspend' }).click();
  await expect(active).toHaveCount(0);
  await guest.goto(`/en/search?city=${city}&checkIn=${isoDate(5)}&checkOut=${isoDate(6)}&guests=2`);
  await expect(guest.getByRole('link', { name: `View: ${hotelName}, Suite` })).toHaveCount(0);
});

// A plain blue 900 x 600 PNG, built here so that no binary file is kept in the repository.
function picture() {
  const [width, height] = [900, 600];
  const chunk = (type: string, data: Buffer) => {
    const body = Buffer.concat([Buffer.from(type), data]);
    const framed = Buffer.alloc(body.length + 8);
    framed.writeUInt32BE(data.length, 0);
    body.copy(framed, 4);
    framed.writeUInt32BE(crc32(body), body.length + 4);
    return framed;
  };
  const header = Buffer.from([0, 0, 0, 0, 0, 0, 0, 0, 8, 2, 0, 0, 0]);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  // Each row starts with the filter byte 0, then red, green and blue per pixel.
  const row = Buffer.concat([Buffer.from([0]), Buffer.alloc(width * 3, Buffer.from([30, 58, 138]))]);
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(Buffer.concat(Array.from({ length: height }, () => row)))),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

// Visible is not enough for an image: a broken one is visible too.
async function expectLoaded(page: Page, name: string) {
  const image = page.getByRole('img', { name, exact: true });
  await expect(image).toBeVisible();
  await expect.poll(() => image.evaluate((element) => (element as HTMLImageElement).naturalWidth)).toBeGreaterThan(0);
}

// A streamed page has already answered 200 when it turns out not to exist, so look at what it says.
async function expectNoPage(page: Page, url: string) {
  await page.goto(url);
  await expect(page.getByText('This page does not exist')).toBeVisible();
}

async function invite(page: Page, email: string, role: 'Manager' | 'Owner') {
  const form = page.getByRole('region', { name: 'Invite a person' });
  await form.getByLabel('Email of the person').fill(email);
  await form.getByLabel('Role').selectOption(role);
  await form.getByRole('button', { name: 'Invite', exact: true }).click();
  const link = form.getByLabel('Invitation link');
  await expect(link).toHaveValue(/\/en\/invitations#token=[0-9A-F]{64}$/);
  return link.inputValue();
}

async function register(page: Page, name: string, email: string) {
  await page.goto('/en/register');
  await page.getByLabel('Your name').fill(name);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
}

async function signIn(page: Page, email: string, secret: string) {
  await page.goto('/en/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(secret);
  await page.getByRole('main').getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
}

function isoDate(daysAhead: number) {
  return new Date(Date.now() + daysAhead * 86_400_000).toISOString().slice(0, 10);
}
