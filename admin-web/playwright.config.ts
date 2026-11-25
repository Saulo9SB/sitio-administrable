import { defineConfig, devices } from '@playwright/test'

/**
 * Pruebas de interfaz en navegador real (e2e/). Levantan `vite` en el puerto 5174.
 * Navegador: en CI, Chromium de Playwright (`npx playwright install chromium`);
 * en local, el Edge instalado (sin descargar nada). Se puede forzar con PW_CHANNEL.
 */
const channel = process.env.PW_CHANNEL ?? (process.env.CI ? undefined : 'msedge')

export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? 'github' : 'list',
  use: {
    baseURL: 'http://localhost:5174',
    channel,
    trace: 'retain-on-failure',
  },
  projects: [
    {
      name: 'movil-360',
      use: { ...devices['Desktop Chrome'], channel, viewport: { width: 360, height: 740 } },
    },
    {
      name: 'escritorio',
      use: { ...devices['Desktop Chrome'], channel, viewport: { width: 1280, height: 800 } },
    },
  ],
  webServer: {
    command: 'npx vite --port 5174 --strictPort',
    url: 'http://localhost:5174',
    reuseExistingServer: !process.env.CI,
    env: { VITE_DEV_PERMISSIONS: 'pedidos.ver,productos.ver', E2E: '1' },
  },
})
