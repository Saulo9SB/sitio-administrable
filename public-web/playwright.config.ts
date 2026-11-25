import { defineConfig, devices } from '@playwright/test'

/**
 * Smoke del build real (e2e/): `npm run build` + `wrangler pages dev dist`, es decir,
 * el mismo runtime de Cloudflare. Navegador: Chromium en CI, Edge instalado en local.
 */
const channel = process.env.PW_CHANNEL ?? (process.env.CI ? undefined : 'msedge')

export default defineConfig({
  testDir: './e2e',
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? 'github' : 'list',
  use: { baseURL: 'http://127.0.0.1:8788', channel, trace: 'retain-on-failure' },
  projects: [
    { name: 'movil-360', use: { ...devices['Desktop Chrome'], channel, viewport: { width: 360, height: 740 } } },
    { name: 'escritorio', use: { ...devices['Desktop Chrome'], channel, viewport: { width: 1280, height: 800 } } },
  ],
  webServer: {
    command: 'npx wrangler pages dev dist --port 8788 --ip 127.0.0.1',
    url: 'http://127.0.0.1:8788/api/health',
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
})
