import { generarTema, PALETA_BASE, temaACss } from '@sitio/tema'
import { describe, expect, it } from 'vitest'

// app/assets/css/tema-base.css lo escribe esta prueba con el generador compartido (@sitio/tema).
// Para regenerarlo: `npm test -- -u`. En CI falla si el archivo no coincide con el generador.
describe('tema-base.css (PUB-003 / INF-019)', () => {
  it('son los colores de la paleta Base tal como los genera @sitio/tema', async () => {
    const css =
      '/* Colores de marca de la paleta Base, generados por @sitio/tema. No editar a mano:\n' +
      ' * se regenera con `npm test -- -u`. Con la BD, /tema.css (PUB-037) los sobrescribe. */\n' +
      temaACss(generarTema(PALETA_BASE))
    await expect(css).toMatchFileSnapshot('../../app/assets/css/tema-base.css')
  })
})
