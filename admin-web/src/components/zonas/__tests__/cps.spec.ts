import { describe, expect, it } from 'vitest'

import { cpsATexto, leerCps } from '../cps'

describe('códigos postales de una zona (ADM-029)', () => {
  it('lee CP solo o CP con colonia, por renglón o por comas, sin duplicados', () => {
    expect(leerCps('37000\n37100 Centro, 37000\n\n37200 Barrio Arriba')).toEqual({
      cps: [
        { cp: '37000', colonia: null },
        { cp: '37100', colonia: 'Centro' },
        { cp: '37200', colonia: 'Barrio Arriba' },
      ],
      errores: [],
    })
  })

  it('un CP inválido se reporta y no se envía', () => {
    const r = leerCps('3700\n37000')
    expect(r.cps).toEqual([{ cp: '37000', colonia: null }])
    expect(r.errores).toEqual(['«3700» no es un código postal de 5 dígitos.'])
  })

  it('vacío pide al menos un CP', () => {
    expect(leerCps('  ').errores).toEqual(['Agrega al menos un código postal.'])
  })

  it('ida y vuelta a texto', () => {
    const cps = [
      { cp: '37000', colonia: null },
      { cp: '37100', colonia: 'Centro' },
    ]
    expect(leerCps(cpsATexto(cps)).cps).toEqual(cps)
  })
})
