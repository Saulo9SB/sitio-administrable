import { forbidNodeModules } from './build/forbid-node-modules'

// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },

  modules: ['@nuxt/eslint'],

  app: {
    head: {
      htmlAttrs: { lang: 'es-MX' },
    },
  },

  // SSR en Cloudflare Pages (guía de hosting; D-05: las rutas /server/api leen la BD).
  nitro: {
    preset: 'cloudflare_pages',
    cloudflare: {
      // Genera la configuración de wrangler con el flag nodejs_compat
      // (lo necesitará el cliente de PostgreSQL de las rutas /server/api).
      deployConfig: true,
      nodeCompat: true,
    },
    hooks: {
      // Solo en `nuxt build` (lo que se publica en Cloudflare); en `nuxt dev` el servidor
      // corre en Node. Va primero para ver el import original, antes de que unenv lo
      // sustituya por un mock.
      'rollup:before'(nitro, config) {
        if (nitro.options.dev) return
        const plugins = Array.isArray(config.plugins) ? config.plugins : [config.plugins]
        config.plugins = [forbidNodeModules(nitro.options.rootDir), ...plugins]
      },
    },
  },

  typescript: {
    strict: true,
  },
})
