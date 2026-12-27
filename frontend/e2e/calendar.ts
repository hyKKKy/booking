import type { Page } from '@playwright/test';

/** Picks a day (yyyy-mm-dd) in the open calendar dialog, going forward month by month to reach it. */
export async function pickDate(page: Page, date: string) {
  const dialog = page.getByRole('dialog');
  const day = dialog.locator(`[data-day="${date}"]:not([data-outside]) button`);
  for (let month = 0; month < 12 && !(await day.isVisible()); month++) {
    await dialog.getByRole('button', { name: 'Go to the Next Month' }).click();
  }
  await day.click();
}
