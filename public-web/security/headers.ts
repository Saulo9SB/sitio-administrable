/**
 * Encabezados de seguridad del sitio público (SEC-013).
 *
 * - `STATIC_SECURITY_HEADERS` van en routeRules: Nitro los aplica a las respuestas del worker
 *   y los escribe en `dist/_headers` para los archivos estáticos de Cloudflare Pages.
 * - La CSP de las páginas HTML se arma por petición (`buildCsp`) con un nonce nuevo,
 *   en server/plugins/csp.ts, porque Nuxt inserta scripts en línea al renderizar.
 */

export const STATIC_SECURITY_HEADERS = {
  'Strict-Transport-Security': 'max-age=31536000; includeSubDomains',
  'X-Content-Type-Options': 'nosniff',
  'X-Frame-Options': 'DENY',
  'Referrer-Policy': 'strict-origin-when-cross-origin',
  'Permissions-Policy': 'camera=(), microphone=(), geolocation=(), payment=(), usb=(), interest-cohort=()',
  'Cross-Origin-Opener-Policy': 'same-origin',
} as const

/** Orígenes externos legítimos. Cambiarlos aquí y en la documentación (public-web/README.md). */
export const EXTERNAL_ORIGINS = {
  /** Cloudflare Turnstile: script y su iframe (INT-006). */
  turnstile: 'https://challenges.cloudflare.com',
  /** Mercado Pago Checkout Pro (D-15): redirección, SDK y recursos de su marca. */
  mercadoPago: {
    sdk: 'https://sdk.mercadopago.com',
    sitio: 'https://*.mercadopago.com',
    mercadoLibre: 'https://*.mercadolibre.com',
    estaticos: 'https://*.mlstatic.com',
  },
} as const

export interface CspOptions {
  /** Nonce de esta respuesta (base64). */
  nonce: string
  /** Origen de las imágenes en R2 (INF-013), p. ej. `https://img.midominio.mx`. Vacío si aún no existe. */
  imagesOrigin?: string
}

/** CSP de las páginas HTML. Sin `'unsafe-inline'` ni `'unsafe-eval'` en scripts. */
export function buildCsp({ nonce, imagesOrigin }: CspOptions): string {
  if (!/^[A-Za-z0-9+/_-]+=*$/.test(nonce)) throw new Error('Nonce inválido para la CSP')
  const images = normalizeOrigin(imagesOrigin)
  const mp = EXTERNAL_ORIGINS.mercadoPago

  const directives: Record<string, string[]> = {
    'default-src': ["'self'"],
    // strict-dynamic: los scripts con nonce pueden cargar otros (Turnstile, SDK de MP);
    // los orígenes listados son el respaldo para navegadores sin CSP3.
    'script-src': ["'self'", `'nonce-${nonce}'`, "'strict-dynamic'", EXTERNAL_ORIGINS.turnstile, mp.sdk],
    // Vue y Nuxt usan atributos style en línea; el riesgo de CSS en línea es bajo.
    'style-src': ["'self'", "'unsafe-inline'"],
    'img-src': ["'self'", 'data:', 'blob:', ...(images ? [images] : []), mp.sitio, mp.estaticos],
    'font-src': ["'self'", 'data:'],
    'connect-src': ["'self'", mp.sitio],
    'frame-src': [EXTERNAL_ORIGINS.turnstile, mp.sitio, mp.mercadoLibre],
    'frame-ancestors': ["'none'"],
    'form-action': ["'self'"],
    'base-uri': ["'self'"],
    'object-src': ["'none'"],
    'upgrade-insecure-requests': [],
  }

  return Object.entries(directives)
    .map(([name, values]) => (values.length ? `${name} ${values.join(' ')}` : name))
    .join('; ')
}

/** Acepta solo un origen https sin ruta; cualquier otra cosa se ignora (no rompe la CSP). */
export function normalizeOrigin(value: string | undefined): string | undefined {
  if (!value) return undefined
  try {
    const url = new URL(value)
    return url.protocol === 'https:' ? url.origin : undefined
  } catch {
    return undefined
  }
}

/** Nonce aleatorio de 128 bits en base64 (Web Crypto: funciona en Cloudflare y en Node). */
export function createNonce(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  return btoa(String.fromCharCode(...bytes))
}

/** Agrega `nonce` a cada `<script>` del HTML que aún no lo tenga. */
export function addNonceToScripts(html: string, nonce: string): string {
  return html.replace(/<script(?![^>]*\bnonce=)(?=[\s>])/gi, `<script nonce="${nonce}"`)
}
