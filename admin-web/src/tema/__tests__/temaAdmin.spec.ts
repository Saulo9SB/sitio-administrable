import { afterEach, describe, expect, it, vi } from 'vitest'
import { PASOS } from '@sitio/tema'

import { aplicarTema, cargarTemaInicial, ID_ESTILO_TEMA, type TemaApi } from '../temaAdmin'

vi.mock('@primeuix/themes', () => ({ updatePreset: vi.fn<() => void>() }))

describe('tema del admin (ADM-040)', () => {
  afterEach(() => {
    document.getElementById(ID_ESTILO_TEMA)?.remove()
    vi.restoreAllMocks()
  })

  it('pasa la escala 50–950 de la marca a PrimeVue y escribe los tokens claro y .app-dark', () => {
    const actualizar = vi.fn<(preset: { semantic: { primary: Record<string, string> } }) => void>()

    aplicarTema({ marca: '#2e6a4f', acento: '#e2577a' }, actualizar)

    const primary = actualizar.mock.calls[0]![0].semantic.primary
    expect(Object.keys(primary).map(Number)).toEqual([...PASOS])
    const css = document.getElementById(ID_ESTILO_TEMA)!.textContent!
    expect(css).toContain(':root {')
    expect(css).toContain('.app-dark {')
    expect(css).toMatch(/--primary: #[0-9a-f]{6};/)
  })

  it('volver a aplicar reemplaza la hoja, no la duplica', () => {
    aplicarTema({ marca: '#2e6a4f', acento: '#e2577a' }, vi.fn<() => void>())
    aplicarTema({ marca: '#9c1f55', acento: '#1f9e86' }, vi.fn<() => void>())
    expect(document.querySelectorAll(`#${ID_ESTILO_TEMA}`)).toHaveLength(1)
  })

  it('si GET /tema falla, sigue con la paleta base sin lanzar', async () => {
    vi.spyOn(console, 'warn').mockImplementation(() => {})
    await expect(
      cargarTemaInicial(() => Promise.reject(new Error('sin red'))),
    ).resolves.toBeUndefined()
    expect(document.getElementById(ID_ESTILO_TEMA)).toBeNull()
  })

  it('con GET /tema aplica los colores efectivos', async () => {
    const tema = { colorMarca: '#2e6a4f', colorAcento: '#e2577a' } as TemaApi
    await expect(cargarTemaInicial(() => Promise.resolve(tema))).resolves.toBe(tema)
    expect(document.getElementById(ID_ESTILO_TEMA)).not.toBeNull()
  })
})
