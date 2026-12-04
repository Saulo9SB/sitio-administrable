import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import InputNumber from 'primevue/inputnumber'

import { ApiError } from '@/api/http'
import { Permisos, type Permiso } from '@/auth/permissions'
import {
  ajusteMinimo,
  almacenesDe,
  errorFechas,
  etiquetaTipo,
  excedeDecimales,
  explicarAjuste,
  parametrosMovimientos,
  pasoDe,
} from '@/components/inventario/inventario'
import { primeVueOptions } from '@/plugins/primevue'
import { useSessionStore } from '@/stores/session'
import InventarioView from '../InventarioView.vue'

type Opciones = { method?: string; body?: unknown }
const apiMock = vi.fn<(ruta: string, opciones?: Opciones) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (ruta: string, opciones?: Opciones) => apiMock(ruta, opciones),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))
window.matchMedia ??= ((query: string) => ({
  matches: false,
  media: query,
  onchange: null,
  addListener: () => {},
  removeListener: () => {},
  addEventListener: () => {},
  removeEventListener: () => {},
  dispatchEvent: () => false,
})) as unknown as typeof window.matchMedia
// jsdom no implementa ResizeObserver (lo usa la lista de pestañas de PrimeVue).
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
}

const ROSA = {
  productoId: 'p1',
  productoNombre: 'Rosa roja',
  sku: 'P-000001',
  almacenId: 'a1',
  almacenCodigo: 'A01',
  almacenNombre: 'Principal',
  sucursalId: 's1',
  stock: 10,
  reservado: 3,
  disponible: 7,
  minimo: 8,
  bajoMinimo: true,
}
const TIERRA = {
  ...ROSA,
  productoId: 'p2',
  productoNombre: 'Tierra negra',
  sku: 'P-000002',
  stock: 2.5,
  reservado: 0,
  disponible: 2.5,
  minimo: 0,
  bajoMinimo: false,
}
const PZA = { id: 'u1', clave: 'PZA', decimales: 0, incremento: 0 }
const KG = { id: 'u2', clave: 'KG', decimales: 3, incremento: 0 }

function responder(extra?: (ruta: string, o?: Opciones) => unknown) {
  apiMock.mockImplementation(async (ruta, o) => {
    const r = extra?.(ruta, o)
    if (r instanceof Error) throw r
    if (r !== undefined) return r
    if (ruta === '/inventory') return [ROSA, TIERRA]
    if (ruta === '/inventory/alerts') return [ROSA]
    if (ruta.startsWith('/inventory/movements?'))
      return { items: [], total: 0, numeroPagina: 1, tamano: 25 }
    if (ruta === '/empresas') return [{ id: 'e1' }]
    if (ruta === '/empresas/e1/sucursales')
      return [
        {
          abreviatura: 'CENTRO',
          nombre: 'Centro',
          activa: true,
          almacenes: [{ id: 'a1', codigo: 'A01', nombre: 'Principal', activo: true }],
        },
      ]
    if (ruta === '/unidades-medida') return [PZA, KG]
    if (ruta === '/products/p1') return { unidadMedidaId: 'u1' }
    if (ruta === '/products/p2') return { unidadMedidaId: 'u2' }
    return {}
  })
}

async function montar(permisos: Permiso[] = [Permisos.inventarioVer, Permisos.inventarioAjustar]) {
  useSessionStore().setPermisos(permisos)
  const w = mount(InventarioView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions]] },
  })
  await flushPromises()
  return w
}

const enDocumento = (testid: string) =>
  document.body.querySelector<HTMLElement>(`[data-testid="${testid}"]`)

function escribir(testid: string, valor: string) {
  const input = enDocumento(testid) as HTMLInputElement
  input.value = valor
  input.dispatchEvent(new Event('input'))
}

enableAutoUnmount(afterEach)

describe('Inventario: existencias, entrada y ajuste (ADM-026)', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('muestra físico, apartado y disponible por almacén y marca lo que está bajo el mínimo', async () => {
    responder()
    const w = await montar()
    const tabla = w.get('[data-testid="tabla-existencias"]').text()
    expect(tabla).toContain('Rosa roja')
    expect(tabla).toContain('A01 Principal')
    expect(tabla).toContain('2.5')
    expect(w.find('[data-testid="bajo-minimo-P-000001"]').exists()).toBe(true)
    expect(w.find('[data-testid="bajo-minimo-P-000002"]').exists()).toBe(false)

    await w.get('[data-testid="buscar"]').setValue('tierra')
    expect(w.get('[data-testid="tabla-existencias"]').text()).not.toContain('Rosa roja')
  })

  it('sin permiso de ajustar no ofrece registrar movimientos', async () => {
    responder()
    const w = await montar([Permisos.inventarioVer])
    expect(w.find('[data-testid="nueva-entrada"]').exists()).toBe(false)
    expect(w.find('[data-testid="entrada-P-000001-A01"]').exists()).toBe(false)
  })

  it('sin existencias muestra un estado vacío explicativo', async () => {
    responder((ruta) => (ruta === '/inventory' ? [] : undefined))
    const w = await montar()
    expect(w.find('[data-testid="tabla-existencias"]').exists()).toBe(false)
    expect(w.text()).toContain('Aún no hay existencias')
  })

  it('el stepper usa los decimales de la unidad y la entrada actualiza el renglón', async () => {
    responder((ruta) =>
      ruta === '/inventory/entries' ? { ...TIERRA, stock: 3.75, disponible: 3.75 } : undefined,
    )
    const w = await montar()
    await w.get('[data-testid="entrada-P-000002-A01"]').trigger('click')
    await flushPromises()

    const stepper = w.findComponent(InputNumber)
    expect(stepper.props('step')).toBe(0.001)
    expect(stepper.props('maxFractionDigits')).toBe(3)
    stepper.vm.$emit('update:modelValue', 1.25)
    escribir('mov-texto', 'Factura 123')
    await flushPromises()
    enDocumento('guardar-movimiento')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/inventory/entries', {
      method: 'POST',
      body: { productoId: 'p2', almacenId: 'a1', cantidad: 1.25, referencia: 'Factura 123' },
    })
    expect(w.get('[data-testid="aviso-inventario"]').text()).toContain('3.75')
  })

  it('un ajuste que deja el físico bajo lo apartado se explica y no se envía', async () => {
    responder()
    const w = await montar()
    await w.get('[data-testid="ajuste-P-000001-A01"]').trigger('click')
    await flushPromises()

    const stepper = w.findComponent(InputNumber)
    expect(stepper.props('step')).toBe(1)
    stepper.vm.$emit('update:modelValue', -8)
    escribir('mov-texto', 'Merma')
    await flushPromises()
    expect(enDocumento('mov-explicacion')?.textContent).toContain('lo más que puedes restar es 7')

    enDocumento('guardar-movimiento')!.click()
    await flushPromises()
    expect(apiMock).not.toHaveBeenCalledWith('/inventory/adjustments', expect.anything())
  })

  it('pide motivo para ajustar y explica un 409 de la API', async () => {
    responder((ruta) =>
      ruta === '/inventory/adjustments'
        ? new ApiError({
            tipo: 'conflicto',
            status: 409,
            mensaje:
              'El ajuste dejaría el físico por debajo de lo apartado para pedidos o en negativo.',
            code: 'ajuste_invalido',
          })
        : undefined,
    )
    const w = await montar()
    await w.get('[data-testid="ajuste-P-000001-A01"]').trigger('click')
    await flushPromises()
    w.findComponent(InputNumber).vm.$emit('update:modelValue', -2)
    await flushPromises()

    enDocumento('guardar-movimiento')!.click()
    await flushPromises()
    expect(enDocumento('dialogo-movimiento')?.textContent).toContain('Escribe el motivo')
    expect(apiMock).not.toHaveBeenCalledWith('/inventory/adjustments', expect.anything())

    escribir('mov-texto', 'Conteo físico')
    await flushPromises()
    enDocumento('guardar-movimiento')!.click()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/inventory/adjustments', {
      method: 'POST',
      body: { productoId: 'p1', almacenId: 'a1', cantidad: -2, motivo: 'Conteo físico' },
    })
    expect(enDocumento('dialogo-movimiento')?.textContent).toContain('pudieron cambiar')
  })
})

const MOVIMIENTO = {
  id: 7,
  ocurridoAt: '2026-12-03T18:30:00Z',
  tipo: 'reserva',
  cantidad: -2,
  motivo: null,
  usuario: 'tienda',
  productoId: 'p1',
  productoNombre: 'Rosa roja',
  sucursalId: 's1',
  sucursalNombre: 'Centro',
  almacenId: 'a1',
  almacenCodigo: 'A01',
  pedidoId: 'o1',
}

describe('Inventario: movimientos y alertas de mínimo (ADM-027)', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('el historial es una tabla paginada en el servidor y filtra por fechas y tipo', async () => {
    responder((ruta) =>
      ruta.startsWith('/inventory/movements?')
        ? { items: [MOVIMIENTO], total: 60, numeroPagina: 1, tamano: 25 }
        : undefined,
    )
    const w = await montar()
    expect(apiMock).toHaveBeenCalledWith('/inventory/movements?pagina=1&tamano=25', undefined)

    const tabla = w.get('[data-testid="tabla-movimientos"]')
    expect(tabla.text()).toContain('Apartado para pedido')
    expect(tabla.text()).toContain('-2')
    expect(tabla.text()).toContain('Centro · A01')

    await w.get('[data-testid="desde"]').setValue('2026-12-01')
    await w.get('[data-testid="hasta"]').setValue('2026-12-03')
    await w.get('[data-testid="filtrar"]').trigger('submit')
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith(
      '/inventory/movements?desde=2026-12-01&hasta=2026-12-03&pagina=1&tamano=25',
      undefined,
    )
  })

  it('sin movimientos explica por qué está vacío y no consulta con fechas al revés', async () => {
    responder()
    const w = await montar()
    expect(w.get('[data-testid="sin-movimientos"]').text()).toContain('en cuanto ocurra el primero')

    await w.get('[data-testid="desde"]').setValue('2026-12-05')
    await w.get('[data-testid="hasta"]').setValue('2026-12-01')
    apiMock.mockClear()
    await w.get('[data-testid="filtrar"]').trigger('submit')
    await flushPromises()
    expect(w.get('[data-testid="error-movimientos"]').text()).toContain('posterior a la final')
    expect(apiMock).not.toHaveBeenCalled()
  })

  it('el panel de alertas cuenta los productos en su mínimo y deja cambiar el mínimo', async () => {
    responder((ruta, o) =>
      o?.method === 'PUT' && ruta === '/inventory/p1/a1/minimum'
        ? { ...ROSA, minimo: 2, bajoMinimo: false }
        : undefined,
    )
    const w = await montar()
    expect(w.get('[data-testid="total-alertas"]').text()).toBe('1')
    expect(w.get('[data-testid="alertas"]').text()).toContain('Rosa roja')

    await w.get('[data-testid="alerta-minimo-P-000001"]').trigger('click')
    await flushPromises()
    const valor = w
      .findAllComponents(InputNumber)
      .find((c) => c.props('inputId') === 'minimo-valor')!
    valor.vm.$emit('update:modelValue', 2)
    await flushPromises()
    enDocumento('guardar-minimo')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/inventory/p1/a1/minimum', {
      method: 'PUT',
      body: { minimo: 2 },
    })
    expect(w.get('[data-testid="aviso-inventario"]').text()).toContain('Mínimo de Rosa roja')
  })
})

describe('reglas del inventario', () => {
  it('historial: parámetros, etiquetas y fechas', () => {
    expect(
      parametrosMovimientos({
        desde: null,
        hasta: '2026-12-03',
        tipo: 'ajuste',
        pagina: 2,
        tamano: 50,
      }),
    ).toBe('hasta=2026-12-03&tipo=ajuste&pagina=2&tamano=50')
    expect(etiquetaTipo('liberacion')).toBe('Liberación de apartado')
    expect(etiquetaTipo('otro')).toBe('otro')
    expect(errorFechas({ desde: '2026-12-02', hasta: '2026-12-01' })).toBeDefined()
    expect(errorFechas({ desde: '2026-12-01', hasta: '2026-12-01' })).toBeUndefined()
  })

  it('paso, decimales y ajuste mínimo', () => {
    expect(pasoDe(undefined)).toBe(1)
    expect(pasoDe(PZA)).toBe(1)
    expect(pasoDe(KG)).toBe(0.001)
    expect(pasoDe({ ...KG, incremento: 0.25 })).toBe(0.25)
    expect(excedeDecimales(2.5, 0)).toBe(true)
    expect(excedeDecimales(2.125, 3)).toBe(false)
    expect(excedeDecimales(2.1255, 3)).toBe(true)
    expect(ajusteMinimo({ stock: 10, reservado: 3 })).toBe(-7)
    expect(explicarAjuste({ stock: 10, reservado: 3 }, -7)).toBeUndefined()
    expect(explicarAjuste({ stock: 2, reservado: 0 }, -3)).toContain('no puede quedar en negativo')
  })

  it('solo ofrece almacenes activos de sucursales activas', () => {
    const opciones = almacenesDe([
      {
        abreviatura: 'CENTRO',
        nombre: 'Centro',
        activa: true,
        almacenes: [
          { id: 'a1', codigo: 'A01', nombre: 'Principal', activo: true },
          { id: 'a2', codigo: 'A02', nombre: 'Bodega', activo: false },
        ],
      },
      {
        abreviatura: 'NORTE',
        nombre: 'Norte',
        activa: false,
        almacenes: [{ id: 'a3', codigo: 'A01', nombre: 'Principal', activo: true }],
      },
    ])
    expect(opciones).toEqual([{ id: 'a1', etiqueta: 'CENTRO · A01 Principal' }])
  })
})
