import { defineConfig } from 'vitest/config'

// Pruebas unitarias de lógica pura (sin entorno Nuxt). Las de componentes con
// entorno Nuxt se agregarán con @nuxt/test-utils cuando haga falta.
export default defineConfig({
  test: {
    include: ['test/unit/**/*.spec.ts'],
    environment: 'node',
  },
})
