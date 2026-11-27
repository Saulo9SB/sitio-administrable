import { describe, expect, it } from 'vitest'

import { aParametros, aQuery, hayFiltros, leerFiltros } from '../filtros'

describe('filtros de pedidos en la URL (ADM-030)', () => {
  it('sin query: valores por omisión', () => {
    expect(leerFiltros({})).toEqual({
      q: '',
      estadoPago: null,
      estadoEntrega: null,
      tipoEntrega: null,
      metodo: null,
      desde: null,
      hasta: null,
      pagina: 1,
      tamano: 25,
    })
  })

  it('lee los filtros válidos e ignora los desconocidos', () => {
    const f = leerFiltros({
      q: 'F-000123',
      estadoPago: 'pagado',
      estadoEntrega: 'inventado',
      tipoEntrega: 'domicilio',
      metodo: 'spei',
      desde: '2026-11-01',
      hasta: 'ayer',
      pagina: '3',
      tamano: '1000',
    })
    expect(f).toMatchObject({
      q: 'F-000123',
      estadoPago: 'pagado',
      estadoEntrega: null,
      tipoEntrega: 'domicilio',
      metodo: 'spei',
      desde: '2026-11-01',
      hasta: null,
      pagina: 3,
      tamano: 25,
    })
  })

  it('ida y vuelta: la URL conserva exactamente los filtros', () => {
    const f = leerFiltros({ estadoEntrega: 'nuevo', metodo: 'tarjeta', pagina: '2', tamano: '50' })
    expect(leerFiltros(aQuery(f) as Record<string, string>)).toEqual(f)
    expect(aQuery(f)).toEqual({
      estadoEntrega: 'nuevo',
      metodo: 'tarjeta',
      pagina: '2',
      tamano: '50',
    })
  })

  it('los parámetros de la API siempre llevan página y tamaño', () => {
    expect(aParametros(leerFiltros({ q: ' ana ', estadoPago: 'pendiente' })).toString()).toBe(
      'pagina=1&tamano=25&q=ana&estadoPago=pendiente',
    )
  })

  it('hayFiltros ignora la paginación', () => {
    expect(hayFiltros(leerFiltros({ pagina: '4' }))).toBe(false)
    expect(hayFiltros(leerFiltros({ tipoEntrega: 'recoger' }))).toBe(true)
  })
})
