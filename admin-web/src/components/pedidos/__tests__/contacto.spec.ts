import { describe, expect, it } from 'vitest'

import { enlaceLlamar, enlaceWhatsApp } from '../contacto'

describe('enlaces de contacto del pedido (ADM-034)', () => {
  it('llamar usa tel: con +52', () => {
    expect(enlaceLlamar('477 123 4567')).toBe('tel:+524771234567')
    expect(enlaceLlamar('524771234567')).toBe('tel:+524771234567')
  })

  it('WhatsApp usa wa.me con el folio en el mensaje', () => {
    const url = enlaceWhatsApp('4771234567', 'F-000123', 'Ana López')!
    expect(url.startsWith('https://wa.me/524771234567?text=')).toBe(true)
    expect(decodeURIComponent(url.split('text=')[1]!)).toBe(
      'Hola Ana, te escribimos por tu pedido F-000123.',
    )
  })

  it('un teléfono que no es de 10 dígitos no genera enlaces', () => {
    expect(enlaceLlamar('12345')).toBeNull()
    expect(enlaceWhatsApp('12345', 'F-1', 'Ana')).toBeNull()
  })
})
