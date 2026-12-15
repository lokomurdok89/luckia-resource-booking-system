import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './e2e',
  forbidOnly: !!process.env.CI,
  use: {
    baseURL: process.env.E2E_BASE_URL || 'http://127.0.0.1:4210',
    browserName: 'chromium',
    channel: process.env.E2E_CHANNEL || undefined,
    timezoneId: 'UTC',
    trace: 'retain-on-failure'
  }
});
