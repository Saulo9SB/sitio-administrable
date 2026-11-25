import { describe, expect, it } from 'vitest'
import { generarTema, PALETA_BASE, temaACss, type Tema } from '../src'

describe('temaACss', () => {
  const tema = generarTema(PALETA_BASE)

  it('escribe los tokens claros en :root y los oscuros en el selector indicado', () => {
    const css = temaACss(tema, '.app-dark')
    expect(css).toContain(':root {\n  --primary: #1d4f80;')
    expect(css).toContain('.app-dark {')
    expect(css).toContain(`--accent: ${tema.oscuro.accent};`)
    expect(css.match(/--[a-z-]+: #[0-9a-f]{6};/g)).toHaveLength(18)
  })

  it('se niega a escribir algo que no sea un color', () => {
    const malicioso = { ...tema, claro: { ...tema.claro, primary: 'red;} body{display:none' } } as Tema
    expect(() => temaACss(malicioso)).toThrow()
  })
})
