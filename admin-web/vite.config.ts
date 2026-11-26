import { fileURLToPath, URL } from 'node:url'

import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import vueDevTools from 'vite-plugin-vue-devtools'

// https://vite.dev/config/
export default defineConfig({
  plugins: [
    vue(),
    // Las pruebas de navegador (E2E=1) corren sin DevTools: su botón inyectado no es parte de la app.
    ...(process.env.E2E ? [] : [vueDevTools()]),
  ],
  // En desarrollo, /api va a la AdminApi local (mismo origen para las cookies de sesión).
  server: {
    proxy: {
      '/api': {
        target: process.env.VITE_API_TARGET ?? 'http://localhost:5265',
        changeOrigin: false,
      },
    },
  },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
})
