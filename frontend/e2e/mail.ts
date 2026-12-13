import { expect, type Page } from '@playwright/test';

// Mailpit from docker compose, where the API sends its emails in development.
const MAIL_URL = process.env.E2E_MAIL_URL ?? 'http://localhost:8025';

/** The link to a page of the app in the newest email to an address, waiting for the email to arrive. */
export async function emailedLink(page: Page, to: string, path: 'confirm-email' | 'invitations') {
  const pattern = new RegExp(`https?://\\S+/${path}#token=[0-9A-F]+`);
  let link: string | undefined;

  await expect
    .poll(
      async () => {
        const found = await page.request.get(`${MAIL_URL}/api/v1/search`, { params: { query: `to:${to}` } });
        for (const { ID } of (await found.json()).messages as { ID: string }[]) {
          const message = await (await page.request.get(`${MAIL_URL}/api/v1/message/${ID}`)).json();
          link = (message.Text as string).match(pattern)?.[0];
          if (link) return true;
        }
        return false;
      },
      { timeout: 30_000 },
    )
    .toBe(true);

  return link!;
}

/** For a signed-in page: follows the link from the email and confirms the address. */
export async function confirmEmail(page: Page, email: string) {
  await page.goto(await emailedLink(page, email, 'confirm-email'));
  await page.getByRole('button', { name: 'Confirm email' }).click();
  await expect(page.getByText('Your email is confirmed.')).toBeVisible();
  await page.goto('/en');
}
