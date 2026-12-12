import { accessSync, constants } from 'node:fs';
import { chromium } from '@playwright/test';

try {
  accessSync(chromium.executablePath(), constants.X_OK);
} catch {
  process.stderr.write('Chromium is missing. Install it with Playwright before running the full profile.\n');
  process.exitCode = 1;
}
