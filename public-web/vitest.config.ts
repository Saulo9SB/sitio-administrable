import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

// Pruebas unitarias sin levantar Nuxt: lógica pura (entorno node) y componentes Vue que no
// dependen de auto-imports de Nuxt (entorno jsdom, indicado en cada archivo).
export default defineConfig({
  plugins: [vue()],
  test: {
    include: ['test/unit/**/*.spec.ts'],
    environment: 'node',
  },
})
