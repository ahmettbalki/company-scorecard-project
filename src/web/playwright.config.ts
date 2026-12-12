import { defineConfig } from '@playwright/test';

const baseURL = process.env.SCORECARD_DEMO_URL;
if (!baseURL) throw new Error('Start the isolated scorecard demo before running Playwright.');

export default defineConfig({
  testDir: './e2e',
  workers: 1,
  retries: 0,
  timeout: 45_000,
  globalTimeout: 120_000,
  reporter: 'line',
  use: {
    baseURL,
    headless: true,
    locale: 'tr-TR',
    timezoneId: 'Europe/Istanbul',
    reducedMotion: 'reduce',
    viewport: { width: 360, height: 720 },
  },
  projects: [{ name: 'chromium', use: { browserName: 'chromium', channel: 'chromium' } }],
});
