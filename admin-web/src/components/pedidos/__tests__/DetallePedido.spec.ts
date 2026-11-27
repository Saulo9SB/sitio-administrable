import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import DetallePedido from '../DetallePedido.vue'

const apiMock = vi.fn<(ruta: string) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string) => apiMock(ruta),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))

const ID = '0193f7a2-0000-7000-8000-000000000123'
const DETALLE = {
  id: ID,
  folio: 'F-000123',
  sucursalId: 's1',
  sucursalNombre: 'Centro',
  cliente: { id: 'c1', nombre: 'Ana López', telefono: '4771234567', correo: 'ana@correo.mx' },
  tipoEntrega: 'domicilio',
  zona: { id: 'z1', nombre: 'Norte' },
  direccion: {
    calle: 'Madero',
    numero: '120',
    interior: null,
    cp: '37000',
    colonia: 'Centro',
    municipio: 'León',
    estado: 'Guanajuato',
    referencias: 'Portón verde',
  },
  notas: 'Tocar fuerte',
  metodoPago: 'spei',
  estadoPago: 'pagado',
  estadoEntrega: 'en_preparacion',
  reserva: 'convertida',
  reembolsoPendiente: false,
  subtotal: 240,
  envio: 60,
  total: 300,
  createdAt: '2026-11-27T16:00:00Z',
  updatedAt: '2026-11-27T16:10:00Z',
  expiresAt: null,
  paidAt: '2026-11-27T16:05:00Z',
  requiereFactura: true,
  datosFactura: {
    rfc: 'LOAA800101AB1',
    razonSocial: 'ANA LÓPEZ',
    regimenFiscal: '612',
    usoCfdi: 'G03',
    codigoPostal: '37000',
  },
  diferenciasFactura: [{ campo: 'razonSocial', pedido: 'ANA LÓPEZ', cliente: 'ANA LOPEZ ARRIAGA' }],
  lineas: [
    {
      id: 'l1',
      productoId: 'p1',
      nombre: 'Martillo 16 oz',
      sku: 'MAR-016',
      unidad: 'H87',
      claveProdServ: null,
      precioUnitario: 120,
      cantidad: 2,
      subtotal: 240,
    },
  ],
  pagos: [
    {
      id: 'pg1',
      metodo: 'spei',
      proveedor: 'manual',
      proveedorPagoId: null,
      estado: 'aprobado',
      monto: 300,
      referencia: 'ABC123',
      usuario: 'caja',
      createdAt: '2026-11-27T16:05:00Z',
      reembolsos: [],
    },
  ],
  historial: [
    {
      id: 1,
      campo: 'estado_entrega',
      valorAnterior: 'nuevo',
      valorNuevo: 'en_preparacion',
      motivo: null,
      usuario: 'caja',
      ocurridoAt: '2026-11-27T16:10:00Z',
    },
  ],
}

const montar = async () => {
  const w = mount(DetallePedido, {
    props: { id: ID },
    global: { plugins: [[PrimeVue, primeVueOptions]] },
  })
  await flushPromises()
  return w
}

enableAutoUnmount(afterEach)

describe('Detalle del pedido (ADM-032)', () => {
  beforeEach(() => {
    apiMock.mockReset()
  })

  it('muestra todos los datos del pedido', async () => {
    apiMock.mockResolvedValue(DETALLE)
    const w = await montar()
    expect(apiMock).toHaveBeenCalledWith(`/orders/${ID}`)
    const t = w.text()
    expect(t).toContain('F-000123')
    expect(t).toContain('Ana López')
    expect(t).toContain('477 123 4567')
    expect(t).toContain('zona Norte')
    expect(t).toContain('Madero 120')
    expect(t).toContain('Referencias: Portón verde')
    expect(t).toContain('Nota: Tocar fuerte')
    expect(t).toContain('Martillo 16 oz')
    expect(w.get('[data-testid="total-detalle"]').text()).toBe('$300.00')
    expect(w.find('[data-estado="pago.pagado"]').exists()).toBe(true)
    expect(w.find('[data-estado="entrega.en_preparacion"]').exists()).toBe(true)
    expect(w.get('[data-testid="reserva"]').text()).toContain('Vendida')
    expect(w.get('[data-testid="pagos"]').text()).toContain('Ref. ABC123')
    expect(w.get('[data-testid="historial"]').text()).toContain('Entrega: nuevo')
  })

  it('avisa si los datos de factura difieren del cliente', async () => {
    apiMock.mockResolvedValue(DETALLE)
    const w = await montar()
    const aviso = w.get('[data-testid="factura-difiere"]').text()
    expect(aviso).toContain('Razón social')
    expect(aviso).toContain('ANA LOPEZ ARRIAGA')
  })

  it('sin diferencias ni factura no hay aviso', async () => {
    apiMock.mockResolvedValue({
      ...DETALLE,
      requiereFactura: false,
      datosFactura: null,
      diferenciasFactura: [],
    })
    const w = await montar()
    expect(w.find('[data-testid="factura"]').exists()).toBe(false)
  })

  it('404 → pedido no encontrado o de otra sucursal', async () => {
    apiMock.mockImplementation(async () => {
      throw new ApiError({ tipo: 'no-encontrado', status: 404, mensaje: 'No encontrado' })
    })
    const w = await montar()
    expect(w.get('[data-testid="error-detalle"]').text()).toContain(
      'Pedido no encontrado o de otra sucursal.',
    )
  })
})

describe('Nota imprimible y contacto (ADM-034)', () => {
  beforeEach(() => {
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('enlaces de llamar y WhatsApp con el teléfono del cliente', async () => {
    apiMock.mockResolvedValue(DETALLE)
    const w = await montar()
    expect(w.get('[data-testid="llamar"]').attributes('href')).toBe('tel:+524771234567')
    expect(w.get('[data-testid="whatsapp"]').attributes('href')).toMatch(
      /^https:\/\/wa\.me\/524771234567\?text=/,
    )
  })

  it('la nota imprimible trae folio, productos, total y dirección', async () => {
    apiMock.mockResolvedValue(DETALLE)
    const w = await montar()
    const nota = document.querySelector('[data-testid="nota-impresion"]')!
    expect(nota.textContent).toContain('Pedido F-000123')
    expect(nota.textContent).toContain('Martillo 16 oz')
    expect(nota.textContent).toContain('$300.00')
    expect(nota.textContent).toContain('Madero 120')
    const print = vi.spyOn(window, 'print').mockImplementation(() => {})
    await w.get('[data-testid="imprimir"]').trigger('click')
    expect(print).toHaveBeenCalled()
  })
})
