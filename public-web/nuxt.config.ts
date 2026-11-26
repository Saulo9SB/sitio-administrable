import { forbidNodeModules } from './build/forbid-node-modules'
import { STATIC_SECURITY_HEADERS } from './security/headers'

// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },

  modules: ['@nuxt/eslint'],

  app: {
    head: {
      htmlAttrs: { lang: 'es-MX' },
      meta: [{ name: 'viewport', content: 'width=device-width, initial-scale=1' }],
      // Una sola fuente variable autoalojada (sistema de diseño "Tienda local").
      link: [
        { rel: 'preload', href: '/fonts/InterVariable-latin.woff2', as: 'font', type: 'font/woff2', crossorigin: '' },
        // Colores del negocio desde la BD (PUB-037); sin BD, la paleta Base de tema-base.css.
        { rel: 'stylesheet', href: '/tema.css' },
      ],
    },
  },

  // Tokens del sistema de diseño → colores de marca base (generados por @sitio/tema) → estilos base.
  css: ['~/assets/css/tokens.css', '~/assets/css/tema-base.css', '~/assets/css/base.css'],

  runtimeConfig: {
    // PRIVADO (solo servidor): cadena del usuario con rol_public, por el pooler en modo
    // transacción (PUB-001). En Cloudflare: secreto NUXT_DATABASE_URL. Nunca va en `public`.
    databaseUrl: '',
    // Secreto de Cloudflare Turnstile (INT-006). En Cloudflare: secreto NUXT_TURNSTILE_SECRET_KEY.
    turnstileSecretKey: '',
    public: {
      // Llave pública del widget de Turnstile (INT-006). En Cloudflare: NUXT_PUBLIC_TURNSTILE_SITE_KEY.
      turnstileSiteKey: '',
      // Nombre que se muestra en el encabezado mientras no hay logo. En Cloudflare: NUXT_PUBLIC_NOMBRE_COMERCIAL.
      nombreComercial: 'Tienda',
      // Origen de las imágenes en R2 (INF-013) para la CSP. En Cloudflare: NUXT_PUBLIC_IMAGES_ORIGIN.
      imagesOrigin: '',
    },
  },

  // Encabezados de seguridad (SEC-013) en todas las respuestas; también se escriben en
  // dist/_headers para los estáticos. La CSP de las páginas va en server/plugins/csp.ts.
  routeRules: {
    '/**': { headers: { ...STATIC_SECURITY_HEADERS } },
    // PUB-033: la página de seguimiento es privada del comprador (el token es la llave): ni caché
    // compartida ni buscadores.
    '/pedido/**': {
      headers: { ...STATIC_SECURITY_HEADERS, 'Cache-Control': 'private, no-store', 'X-Robots-Tag': 'noindex, nofollow' },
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
