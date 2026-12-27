import { expect, request, test } from '@playwright/test';

import { pickDate } from './calendar';

const API = process.env.E2E_API_URL ?? 'http://localhost:5183';
const admin = { email: process.env.E2E_ADMIN_EMAIL, password: process.env.E2E_ADMIN_PASSWORD };
const run = Date.now().toString(36);
const city = `Testville-${run}`;
const hotelName = `Crown ${run}`;

// A hotel added by an admin is published at once, so the test seeds its own data through the API.
test.beforeAll(async () => {
  test.skip(!admin.email || !admin.password, 'Set E2E_ADMIN_EMAIL and E2E_ADMIN_PASSWORD of an admin account.');

  const anonymous = await request.newContext({ baseURL: API });
  const login = await anonymous.post('/api/auth/login', { data: admin });
  expect(login.ok()).toBeTruthy();
  const { accessToken } = await login.json();
  const api = await request.newContext({ baseURL: API, extraHTTPHeaders: { Authorization: `Bearer ${accessToken}` } });

  const hotel = await api.post('/api/hotels', { data: { name: hotelName, address: '1 Main street', city } });
  expect(hotel.status()).toBe(201);
  const roomType = await api.post('/api/roomtypes', {
    data: { name: 'Double', capacity: 2, basePrice: 1500, hotelId: (await hotel.json()).id },
  });
  expect(roomType.status()).toBe(201);
  const roomTypeId = (await roomType.json()).id;
  const room = await api.post('/api/rooms', { data: { number: '101', roomTypeId } });
  expect(room.status()).toBe(201);
});

test('a guest registers, books, pays and cancels', async ({ page, context }) => {
  await page.goto('/en');
  await page.getByRole('search').getByLabel('Where to').fill(city);
  // Choosing the check-in moves the same calendar on to the check-out.
  await page.getByRole('button', { name: 'Check-in' }).click();
  await pickDate(page, isoDate(10));
  await pickDate(page, isoDate(12));
  await page.getByRole('button', { name: 'Search' }).click();

  await page.getByRole('link', { name: `View: ${hotelName}, Double` }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(hotelName);
  await page.getByRole('link', { name: 'Reserve' }).click();

  // Booking needs an account: sign-up returns to the checkout.
  await page.getByRole('link', { name: 'Create account' }).click();
  await page.getByLabel('Your name').fill('Test Guest');
  await page.getByLabel('Email').fill(`guest-${run}@example.com`);
  await page.getByLabel('Password').fill(`secret-${run}-passphrase`);
  await page.getByRole('button', { name: 'Create account' }).click();

  await page.getByRole('button', { name: 'Book and continue' }).click();
  await expect(page.getByRole('timer')).toHaveText(/^1[45]:\d\d$/);

  // The tokens are out of reach of page scripts.
  expect(await page.evaluate(() => document.cookie)).not.toContain('bp_');

  // Without the access cookie the proxy gets a new one from the refresh token.
  await context.clearCookies({ name: 'bp_at' });
  await page.reload();
  await expect(page.getByRole('button', { name: 'Pay (test mode)' })).toBeVisible();
  expect((await context.cookies()).map((cookie) => cookie.name)).toContain('bp_at');

  await page.getByRole('button', { name: 'Pay (test mode)' }).click();
  await expect(page.getByText('Confirmed', { exact: true })).toBeVisible();

  await page.getByText('Cancel booking').click();
  await page.getByRole('button', { name: 'Yes, cancel' }).click();
  await expect(page.getByText('Cancelled', { exact: true })).toBeVisible();

  await page.getByRole('link', { name: 'My bookings' }).first().click();
  await expect(page.getByText(hotelName)).toBeVisible();

  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible();
  await page.goto('/en/account/bookings');
  await expect(page).toHaveURL(/\/en\/login\?returnTo=/);
});

function isoDate(daysAhead: number) {
  return new Date(Date.now() + daysAhead * 86_400_000).toISOString().slice(0, 10);
}
