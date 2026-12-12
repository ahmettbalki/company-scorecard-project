import { expect, test } from '@playwright/test';
import { writeFile } from 'node:fs/promises';
import { join } from 'node:path';

test('shows seeded revenue at mobile width and recovers from an error', async ({ page }) => {
  await page.clock.setFixedTime(new Date('2026-12-15T09:00:00Z'));
  await page.goto('/');

  await expect(page.getByRole('heading', { name: 'Aylık karne' })).toBeVisible();
  await expect(page.getByText('Aralık 2026')).toBeVisible();
  await expect(page.getByText('100.000 TL')).toBeVisible();
  await expect(page.getByText('25.000 TL')).toBeVisible();
  await expect(page.getByRole('progressbar')).toHaveAttribute('aria-valuetext', '%25 gerçekleşti');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(360);

  const interruptionProbe = process.env.SCORECARD_INTERRUPT_PROBE_DIR;
  if (interruptionProbe) {
    await writeFile(join(interruptionProbe, 'chromium-ready'), 'ready\n');
    await new Promise<void>((resolve) => setTimeout(resolve, 30_000));
  }

  await page.route('**/api/demo/scorecard', (route) => route.fulfill({ status: 503 }), { times: 1 });
  await page.reload();

  await expect(page.getByRole('alert')).toHaveText('Karne yüklenemedi.');
  const retry = page.getByRole('button', { name: 'Tekrar dene' });
  await page.keyboard.press('Tab');
  await expect(retry).toBeFocused();
  await page.keyboard.press('Enter');

  await expect(page.getByText('25.000 TL')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});
