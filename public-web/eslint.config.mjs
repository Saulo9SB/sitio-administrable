// @ts-check
import withNuxt from './.nuxt/eslint.config.mjs'

export default withNuxt({
  // Salidas generadas: build, wrangler (pages dev) y reportes de Playwright.
  ignores: ['dist/**', '.wrangler/**', 'test-results/**', 'playwright-report/**'],
})
