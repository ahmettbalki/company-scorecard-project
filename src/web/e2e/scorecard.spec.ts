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

  await test.step('pilot keyboard entry, long organization name, and accepted URL variants', async () => {
    const shell = await page.request.get('/');
    expect(shell.ok()).toBe(true);
    const pilotPaths = ['/karne/', '/Karne', '/Parola-Belirle/'];
    await page.route((url) => pilotPaths.includes(url.pathname), (route) => route.fulfill({ response: shell }));

    let signedIn = false;
    const organization = 'A'.repeat(120);
    await page.route('**/api/pilot/**', async (route) => {
      const path = new URL(route.request().url()).pathname;
      switch (path) {
        case '/api/pilot/session':
          await route.fulfill(signedIn ? { json: { canReadScorecard: true } } : { status: 401 });
          break;
        case '/api/pilot/csrf':
          await route.fulfill({ json: { token: 'pilot-browser-test' } });
          break;
        case '/api/pilot/login':
          expect(route.request().postDataJSON()).toEqual({
            email: 'pilot@example.test',
            password: 'Browser-Test-88!',
          });
          signedIn = true;
          await route.fulfill({ json: { canReadScorecard: true } });
          break;
        case '/api/pilot/scorecard':
          await route.fulfill({
            json: {
              organization,
              scorecard: { period: '2026-12', currency: 'TRY', target: '100000', collected: '25000', progressPercent: '25' },
            },
          });
          break;
        case '/api/pilot/logout':
          signedIn = false;
          await route.fulfill({ status: 204 });
          break;
        default:
          throw new Error('Unexpected pilot path: ' + path);
      }
    });

    await page.goto('/karne/');
    await expect(page.getByRole('heading', { name: 'Oturum aç' })).toBeVisible();
    const email = page.getByLabel('E-posta', { exact: true });
    const password = page.getByLabel('Parola', { exact: true });
    const signIn = page.getByRole('button', { name: 'Giriş yap' });
    await page.keyboard.press('Tab');
    await expect(email).toBeFocused();
    await page.keyboard.press('Tab');
    await expect(password).toBeFocused();
    await page.keyboard.press('Tab');
    await expect(signIn).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(email).toBeFocused();
    await expect(email).toHaveAccessibleDescription('E-posta adresinizi girin.');
    await page.keyboard.insertText('pilot@example.test');
    await page.keyboard.press('Tab');
    await expect(password).toBeFocused();
    await page.keyboard.insertText('Browser-Test-88!');
    await page.keyboard.press('Tab');
    await page.keyboard.press('Enter');

    await expect(page.getByRole('heading', { name: 'Aylık karne' })).toBeVisible();
    await expect(page.getByText('Aralık 2026')).toBeVisible();
    const organizationName = page.getByText(organization, { exact: true });
    await expect(organizationName).toBeVisible();
    expect(await organizationName.evaluate((name) => name.scrollWidth)).toBeLessThanOrEqual(
      await organizationName.evaluate((name) => name.clientWidth),
    );
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(360);
    await page.keyboard.press('Tab');
    await expect(page.getByRole('button', { name: 'Çıkış yap' })).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(page.getByRole('heading', { name: 'Oturum aç' })).toBeVisible();
    await expect(organizationName).toHaveCount(0);

    await page.goto('/Karne');
    await expect(page.getByRole('heading', { name: 'Oturum aç' })).toBeVisible();
    await page.goto('/Parola-Belirle/#account=pilot&proof=sample');
    await expect(page.getByRole('heading', { name: 'Parola belirle' })).toBeVisible();
    await expect(page.getByLabel('Yeni parola')).toBeVisible();
  });
});
