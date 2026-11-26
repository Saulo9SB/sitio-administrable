import { describe, expect, it } from 'vitest'
import { generarTema, PALETA_BASE } from '@sitio/tema'

import type { Sql } from '../../server/utils/db'
import { cssDelTema, leerColoresTema, obtenerPagina } from '../../server/utils/publico'

/** `sql` falso: responde las filas indicadas (o falla) a cualquier consulta. */
const sqlQueDevuelve = (filas: unknown[]) => (async () => filas) as unknown as Sql
const sqlCaido = (async () => {
  throw new Error('connect ECONNREFUSED')
}) as unknown as Sql

describe('/api/page (PUB-002)', () => {
  it('devuelve el documento de v_public_page', async () => {
    const page = { home: { title: 'Florería Pétalos' }, sections: [], footer: {} }
    await expect(obtenerPagina(sqlQueDevuelve([{ page }]))).resolves.toEqual(page)
  })

  it('con la BD caída responde 503 con un cuerpo controlado, sin el error interno', async () => {
    const error = await obtenerPagina(sqlCaido).catch((e) => e)
    expect(error.statusCode).toBe(503)
    expect(error.data).toEqual({ code: 'bd_no_disponible', detail: expect.stringContaining('Intenta de nuevo') })
    expect(JSON.stringify(error.data)).not.toContain('ECONNREFUSED')
  })
})

describe('/tema.css (PUB-037)', () => {
  it('genera las variables de la marca en html:root y su bloque oscuro', () => {
    const css = cssDelTema({ color_marca: '#2e6a4f', color_acento: '#e2577a' })
    const tema = generarTema({ marca: '#2e6a4f', acento: '#e2577a' })

    expect(css).toMatch(/^html:root \{/)
    expect(css).toContain('html:root[data-theme="dark"] {')
    expect(css).toContain(`--primary: ${tema.claro.primary};`)
  })

  it('sin colores (BD caída) usa la paleta Base, nunca falla', async () => {
    const colores = await leerColoresTema(sqlCaido)
    expect(colores).toBeUndefined()
    expect(cssDelTema(colores)).toContain(`--primary: ${generarTema(PALETA_BASE).claro.primary};`)
  })

  it('un color que no es hex no se interpola: se usa la paleta Base', () => {
    const css = cssDelTema({ color_marca: 'red;}body{display:none', color_acento: '#e2577a' })
    expect(css).not.toContain('display:none')
    expect(css).toContain(`--primary: ${generarTema(PALETA_BASE).claro.primary};`)
  })
})
