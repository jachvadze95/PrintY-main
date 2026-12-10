import { defineConfig, devices } from '@playwright/test'

// The app is started by the AppHost (dotnet run --project src/AppHost), not by Playwright.
// The realm's redirect URI is http://localhost:5173, so the default base URL keeps `localhost`.
const baseURL = process.env.PRINTX_WEB_URL ?? 'http://localhost:5173'

export default defineConfig({
  testDir: './tests',
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: 0,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL,
    locale: 'en-US',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
