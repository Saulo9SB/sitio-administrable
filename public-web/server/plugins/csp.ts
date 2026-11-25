import { addNonceToScripts, buildCsp, createNonce } from '../../security/headers'

/**
 * CSP con nonce por petición para las páginas HTML (SEC-013).
 * En `nuxt dev` no se aplica: Vite inyecta scripts y websockets que la CSP bloquearía.
 */
export default defineNitroPlugin((nitroApp) => {
  if (import.meta.dev) return

  nitroApp.hooks.hook('render:html', (html, { event }) => {
    const nonce = createNonce()
    const sign = (parts: string[]) => parts.map((part) => addNonceToScripts(part, nonce))

    html.head = sign(html.head)
    html.bodyPrepend = sign(html.bodyPrepend)
    html.body = sign(html.body)
    html.bodyAppend = sign(html.bodyAppend)

    const { imagesOrigin } = useRuntimeConfig(event).public
    setResponseHeader(event, 'Content-Security-Policy', buildCsp({ nonce, imagesOrigin }))
  })
})
