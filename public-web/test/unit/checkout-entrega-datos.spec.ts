import { describe, expect, it } from 'vitest'

import {
  direccionParaPedido,
  explicarErrorPedido,
  metodosParaEntrega,
  textoVencimiento,
  evaluarEntrega,
  NOMBRE_MAXIMO,
  sinErrores,
  validarContacto,
  validarDireccion,
  type DatosContacto,
  type Direccion,
} from '../../app/utils/checkout'

const ZONA = { id: 'z1', nombre: 'Centro', costo: 45, minimoCompra: 300 }

describe('checkout paso 1: Entrega (PUB-026)', () => {
  it('sin elegir forma de entrega no se avanza', () => {
    expect(evaluarEntrega(null, null, 500)).toMatchObject({ valido: false, envio: 0 })
  })

  it('mostrador no cobra envío ni pide zona', () => {
    expect(evaluarEntrega('recoger', null, 10)).toEqual({ valido: true, envio: 0, faltante: 0, mensaje: null })
  })

  it('domicilio pide zona', () => {
    expect(evaluarEntrega('domicilio', null, 500)).toMatchObject({ valido: false, mensaje: 'Elige tu zona de entrega.' })
  })

  it('domicilio con mínimo alcanzado suma el costo de la zona', () => {
    expect(evaluarEntrega('domicilio', ZONA, 300)).toEqual({ valido: true, envio: 45, faltante: 0, mensaje: null })
  })

  it('subtotal bajo el mínimo → mensaje con el monto faltante', () => {
    const r = evaluarEntrega('domicilio', ZONA, 250.5)
    expect(r.valido).toBe(false)
    expect(r.faltante).toBe(49.5)
    expect(r.mensaje).toContain('Centro')
    expect(r.mensaje).toMatch(/Te faltan \$49\.50/)
  })

  it('el faltante se redondea a centavos', () => {
    expect(evaluarEntrega('domicilio', { ...ZONA, minimoCompra: 0.3 }, 0.1).faltante).toBe(0.2)
  })
})

const contacto = (c: Partial<DatosContacto> = {}): DatosContacto => ({
  nombre: 'Ana López', telefono: '477 123 4567', correo: '', notas: '', ...c,
})

describe('checkout paso 2: Datos de contacto (PUB-027)', () => {
  it('datos completos no tienen errores; el teléfono acepta espacios y guiones', () => {
    expect(validarContacto(contacto())).toEqual({})
    expect(validarContacto(contacto({ telefono: '477-123-45-67', correo: 'ana@correo.mx' }))).toEqual({})
  })

  it('teléfono con 9 dígitos → error en el campo', () => {
    expect(validarContacto(contacto({ telefono: '477123456' })).telefono).toBe('El teléfono debe tener 10 dígitos (llevas 9).')
  })

  it.each([
    ['nombre', { nombre: '   ' }],
    ['nombre', { nombre: 'a'.repeat(NOMBRE_MAXIMO + 1) }],
    ['telefono', { telefono: '' }],
    ['telefono', { telefono: '47712345678' }],
    ['correo', { correo: 'ana@' }],
    ['notas', { notas: 'x'.repeat(501) }],
  ])('%s inválido', (campo, cambio) => {
    expect(Object.keys(validarContacto(contacto(cambio)))).toEqual([campo])
  })

  it('el nombre en el límite exacto es válido', () => {
    expect(validarContacto(contacto({ nombre: 'a'.repeat(NOMBRE_MAXIMO) }))).toEqual({})
  })
})

const direccion = (d: Partial<Direccion> = {}): Direccion => ({
  calle: 'Madero', numero: '120', interior: '', codigoPostal: '37000', colonia: 'Centro',
  municipio: 'León', estado: 'Guanajuato', referencias: '', ...d,
})

describe('checkout paso 2: Dirección a domicilio (PUB-027)', () => {
  it('dirección completa no tiene errores', () => {
    expect(sinErrores(validarDireccion(direccion()))).toBe(true)
  })

  it('CP de 4 dígitos → error del CP, sin pedir colonia todavía', () => {
    expect(validarDireccion(direccion({ codigoPostal: '3700', colonia: '' }))).toEqual({
      codigoPostal: 'El código postal tiene 5 dígitos.',
    })
  })

  it('CP válido sin colonia elegida → pide la colonia', () => {
    expect(validarDireccion(direccion({ colonia: '' }))).toEqual({ colonia: 'Elige tu colonia.' })
  })

  it('calle y número obligatorios', () => {
    expect(Object.keys(validarDireccion(direccion({ calle: ' ', numero: '' })))).toEqual(['calle', 'numero'])
  })

  it('la dirección para el pedido recorta y deja nulos los opcionales vacíos', () => {
    expect(direccionParaPedido(direccion({ calle: ' Madero ', interior: ' ' }))).toEqual({
      calle: 'Madero', numero: '120', interior: null, cp: '37000', colonia: 'Centro',
      municipio: 'León', estado: 'Guanajuato', referencias: null,
    })
  })
})

describe('checkout paso 3: Pago (PUB-029)', () => {
  const METODOS = [
    { clave: 'tarjeta', nombre: 'Tarjeta', vencimientoMinutos: 30 },
    { clave: 'efectivo_mostrador', nombre: 'Efectivo en mostrador', vencimientoMinutos: 1440 },
    { clave: 'efectivo_domicilio', nombre: 'Efectivo al recibir', vencimientoMinutos: null },
    { clave: 'spei', nombre: 'Transferencia SPEI', vencimientoMinutos: 720 },
  ]

  it('al recoger no ofrece efectivo a domicilio', () => {
    expect(metodosParaEntrega(METODOS, 'recoger').map((m) => m.clave)).toEqual(['tarjeta', 'efectivo_mostrador', 'spei'])
  })

  it('a domicilio no ofrece efectivo en mostrador', () => {
    expect(metodosParaEntrega(METODOS, 'domicilio').map((m) => m.clave)).toEqual(['tarjeta', 'efectivo_domicilio', 'spei'])
  })

  it('explica el apartado en minutos u horas', () => {
    expect(textoVencimiento(30)).toBe('Apartamos tu pedido 30 minutos mientras pagas.')
    expect(textoVencimiento(60)).toBe('Apartamos tu pedido 1 hora mientras pagas.')
    expect(textoVencimiento(1440)).toBe('Apartamos tu pedido 24 horas mientras pagas.')
    expect(textoVencimiento(null)).toBeNull()
  })
})

describe('checkout: errores al confirmar (PUB-031)', () => {
  it.each([
    ['stock_insuficiente', 'carrito'],
    ['tienda_cerrada', 'ninguna'],
    ['limite_pedidos', 'ninguna'],
    ['minimo_no_alcanzado', 'entrega'],
    ['datos_invalidos', 'datos'],
    ['turnstile_invalido', 'reintentar'],
  ])('%s → volver a %s', (codigo, accion) => {
    expect(explicarErrorPedido(codigo).accion).toBe(accion)
  })

  it('sin conexión dice que el carrito sigue guardado', () => {
    expect(explicarErrorPedido(undefined, 503).mensaje).toContain('carrito sigue guardado')
  })
})
