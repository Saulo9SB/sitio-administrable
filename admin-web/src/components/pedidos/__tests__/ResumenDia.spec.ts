import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'

import ResumenDia from '../ResumenDia.vue'
import { hoyNegocio } from '../filtros'

const apiMock = vi.fn<(ruta: string) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string) => apiMock(ruta),
}))

enableAutoUnmount(afterEach)

describe('Resumen del día (ADM-035)', () => {
  beforeEach(() => {
    apiMock.mockReset()
  })

  it('hoy se calcula en la hora del negocio', () => {
    // 2026-11-28 03:00 UTC = 27 de noviembre a las 21:00 en León.
    expect(hoyNegocio(new Date('2026-11-28T03:00:00Z'))).toBe('2026-11-27')
  })

  it('muestra pedidos, total, pendientes y total por método', async () => {
    apiMock.mockResolvedValue({
      fecha: '2026-11-27',
      pedidos: 5,
      cancelados: 1,
      total: 1450.5,
      cobrado: 900,
      pendientesPago: 2,
      pendientesEntrega: 3,
      porMetodo: [
        { metodo: 'spei', pedidos: 2, total: 550.5 },
        { metodo: 'tarjeta', pedidos: 2, total: 900 },
      ],
    })
    const w = mount(ResumenDia)
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith(`/orders/summary?fecha=${hoyNegocio()}`)
    expect(w.get('[data-testid="tarjeta-pedidos"]').text()).toContain('5')
    expect(w.get('[data-testid="tarjeta-pedidos"]').text()).toContain('1 cancelados')
    expect(w.get('[data-testid="tarjeta-total"]').text()).toContain('$1,450.50')
    expect(w.get('[data-testid="tarjeta-pendientes-pago"]').text()).toContain('2')
    expect(w.get('[data-testid="por-metodo"]').text()).toContain('SPEI: $550.50')
  })

  it('un día sin pedidos muestra ceros, no error', async () => {
    apiMock.mockResolvedValue({
      fecha: '2026-11-01',
      pedidos: 0,
      cancelados: 0,
      total: 0,
      cobrado: 0,
      pendientesPago: 0,
      pendientesEntrega: 0,
      porMetodo: [],
    })
    const w = mount(ResumenDia)
    await flushPromises()
    expect(w.get('[data-testid="tarjeta-pedidos"]').text()).toContain('0')
    expect(w.get('[data-testid="tarjeta-total"]').text()).toContain('$0.00')
    expect(w.find('[data-testid="error-resumen"]').exists()).toBe(false)
    expect(w.find('[data-testid="por-metodo"]').exists()).toBe(false)
  })

  it('cambiar la fecha pide ese día; si falla, ceros y aviso', async () => {
    apiMock
      .mockResolvedValueOnce({ pedidos: 1, porMetodo: [] })
      .mockRejectedValueOnce(new Error('caída'))
    const w = mount(ResumenDia)
    await flushPromises()
    await w.get('[data-testid="fecha-resumen"]').setValue('2026-11-20')
    await flushPromises()
    expect(apiMock).toHaveBeenLastCalledWith('/orders/summary?fecha=2026-11-20')
    expect(w.get('[data-testid="error-resumen"]').text()).toContain('No pudimos cargar el resumen')
    expect(w.get('[data-testid="tarjeta-pedidos"]').text()).toContain('0')
  })
})
