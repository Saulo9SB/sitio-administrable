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
  // Por HTTPS: la API emite las cookies de sesión y CSRF con Secure siempre, también en desarrollo,
  // y rechaza el login si la petición le llega por HTTP. `secure: false` acepta el certificado de
  // desarrollo de .NET (autofirmado); solo aplica a este proxy local.
  server: {
    proxy: {
      '/api': {
        target: process.env.VITE_API_TARGET ?? 'https://localhost:7197',
        changeOrigin: false,
        secure: false,
      },
    },
  },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
})
