import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'

import {
  ESPERA_MAXIMA_MS,
  INTERVALO_MS,
  pedidosParaAvisar,
  siguienteEspera,
  usePollingPedidos,
} from '../polling'

const apiMock = vi.fn<(ruta: string) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string) => apiMock(ruta),
}))

enableAutoUnmount(afterEach)

describe('reglas del polling de pedidos (ADM-031)', () => {
  it('30 s normal; con fallos espera más, hasta 5 min', () => {
    expect(siguienteEspera(0)).toBe(INTERVALO_MS)
    expect(siguienteEspera(1)).toBe(60_000)
    expect(siguienteEspera(2)).toBe(120_000)
    expect(siguienteEspera(10)).toBe(ESPERA_MAXIMA_MS)
  })

  it('avisa los pedidos nuevos y los recién pagados, no otros cambios', () => {
    const conocidos = new Map([
      ['a', 'pendiente'],
      ['b', 'pagado'],
      ['c', 'pendiente'],
    ])
    const avisar = pedidosParaAvisar(conocidos, [
      { id: 'a', estadoPago: 'pagado' },
      { id: 'b', estadoPago: 'pagado' },
      { id: 'c', estadoPago: 'vencido' },
      { id: 'd', estadoPago: 'pendiente' },
    ])
    expect(avisar).toEqual(['a', 'd'])
    expect(conocidos.get('c')).toBe('vencido')
    expect(pedidosParaAvisar(conocidos, [{ id: 'd', estadoPago: 'pendiente' }])).toEqual([])
  })
})

describe('usePollingPedidos (ADM-031)', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    apiMock.mockReset()
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  const montar = (alAvisar: (ids: string[]) => void) => {
    let api!: ReturnType<typeof usePollingPedidos>
    mount(
      defineComponent({
        setup() {
          api = usePollingPedidos(alAvisar)
          return () => h('div')
        },
      }),
    )
    return () => api
  }

  it('cada 30 s revisa cambios y avisa los nuevos', async () => {
    apiMock.mockResolvedValue({
      items: [{ id: 'n1', estadoPago: 'pendiente' }],
      marca: '2026-11-27T17:00:00Z',
    })
    const avisos: string[][] = []
    montar((ids) => avisos.push(ids))
    expect(apiMock).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(INTERVALO_MS)
    await flushPromises()
    expect(apiMock).toHaveBeenCalledTimes(1)
    expect(apiMock.mock.calls[0]![0]).toMatch(/^\/orders\/changes\?since=/)
    expect(avisos).toEqual([['n1']])
    await vi.advanceTimersByTimeAsync(INTERVALO_MS)
    expect(apiMock.mock.calls[1]![0]).toBe('/orders/changes?since=2026-11-27T17%3A00%3A00Z')
  })

  it('un error de red no detiene el polling: reintenta con espera creciente', async () => {
    apiMock.mockRejectedValueOnce(new Error('red')).mockResolvedValue({ items: [], marca: 'x' })
    const api = montar(() => {})
    await vi.advanceTimersByTimeAsync(INTERVALO_MS)
    expect(api().fallos.value).toBe(1)
    await vi.advanceTimersByTimeAsync(INTERVALO_MS)
    expect(apiMock).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(INTERVALO_MS)
    expect(apiMock).toHaveBeenCalledTimes(2)
    expect(api().fallos.value).toBe(0)
  })

  it('los pedidos ya mostrados no se avisan como nuevos', async () => {
    apiMock.mockResolvedValue({ items: [{ id: 'v1', estadoPago: 'pendiente' }], marca: 'x' })
    const avisos: string[][] = []
    const api = montar((ids) => avisos.push(ids))
    api().conocer([{ id: 'v1', estadoPago: 'pendiente' }])
    await vi.advanceTimersByTimeAsync(INTERVALO_MS)
    expect(avisos).toEqual([])
  })
})
