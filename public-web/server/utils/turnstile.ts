/**
 * Verificación de Cloudflare Turnstile en el servidor (INT-006). La usará `/api/orders` antes de
 * crear un pedido. Un token vacío, vencido, de otro sitio o ya usado devuelve `false` (Turnstile
 * acepta cada token una sola vez). Si Cloudflare no responde, también `false`: sin verificación no
 * se crea el pedido.
 *
 * Llaves de prueba de Cloudflare para desarrollo local (no son secretas):
 *   secreto que siempre pasa  1x0000000000000000000000000000000AA
 *   secreto que siempre falla 2x0000000000000000000000000000000AA
 */
export const URL_SITEVERIFY = 'https://challenges.cloudflare.com/turnstile/v0/siteverify'

export interface OpcionesTurnstile {
  secreto: string
  /** Para pruebas: reemplaza `fetch`. */
  fetchFn?: typeof fetch
  /** Milisegundos de espera máxima a Cloudflare. */
  timeoutMs?: number
}

export async function verificarTurnstile(
  token: string | null | undefined,
  ip: string | null | undefined,
  { secreto, fetchFn = fetch, timeoutMs = 5000 }: OpcionesTurnstile,
): Promise<boolean> {
  if (!token || !token.trim() || token.length > 2048 || !secreto) return false

  const cuerpo = new URLSearchParams({ secret: secreto, response: token })
  if (ip) cuerpo.set('remoteip', ip)

  try {
    const respuesta = await fetchFn(URL_SITEVERIFY, {
      method: 'POST',
      body: cuerpo,
      signal: AbortSignal.timeout(timeoutMs),
    })
    if (!respuesta.ok) return false
    const datos = (await respuesta.json()) as { success?: boolean }
    return datos.success === true
  } catch {
    return false
  }
}
