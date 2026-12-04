import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import SucursalesEmpresa from '../SucursalesEmpresa.vue'
import { accionesAlmacen, cuerpoSucursal, pedidosDelConflicto, SUCURSAL_VACIA } from '../sucursales'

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

const A01 = { id: 'a1', codigo: 'A01', nombre: 'Principal', esPrincipal: true, activo: true }
const A02 = { id: 'a2', codigo: 'A02', nombre: 'Bodega', esPrincipal: false, activo: true }
const CENTRO = {
  id: 's1',
  empresaId: 'e1',
  abreviatura: 'CENTRO',
  nombre: 'Centro',
  direccion: null,
  telefono: '4771234567',
  horario: null,
  mapaUrl: null,
  codigoPostal: '37000',
  encargadoId: null,
  activa: true,
  almacenes: [A01, A02],
  modificado: { updatedAt: '2026-12-01T10:00:00Z', updatedBy: 'admin' },
}
const SIN_DEPENDENCIAS = {
  almacenes: [
    { id: 'a1', codigo: 'A01', nombre: 'Principal' },
    { id: 'a2', codigo: 'A02', nombre: 'Bodega' },
  ],
  pedidosPendientes: [],
  usuarios: [{ id: 'u1', nombre: 'Ana', correo: 'ana@tienda.mx' }],
}
const PEDIDO = { id: 'p1', folio: 'CENTRO-0007', estadoPago: 'Pagado', estadoEntrega: 'Preparando' }

function responder(extra?: (ruta: string, o?: Opciones) => unknown) {
  apiMock.mockImplementation(async (ruta, o) => {
    const r = extra?.(ruta, o)
    if (r instanceof Error) throw r
    if (r !== undefined) return r
    if (ruta === '/empresas/e1/sucursales' && !o?.method) return [CENTRO]
    return {}
  })
}

async function montar() {
  const w = mount(SucursalesEmpresa, {
    props: { empresaId: 'e1' },
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions]] },
  })
  await flushPromises()
  return w
}

const enDocumento = (testid: string) =>
  document.body.querySelector<HTMLElement>(`[data-testid="${testid}"]`)

enableAutoUnmount(afterEach)

describe('Sucursales y almacenes (ADM-010)', () => {
  beforeEach(() => {
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('lista las sucursales; el A01 lleva la etiqueta Principal y no se puede desactivar', async () => {
    responder()
    const w = await montar()
    expect(w.get('[data-testid="tabla-sucursales"]').text()).toContain('Centro')

    await w.get('[data-testid="almacenes-CENTRO"]').trigger('click')
    const a01 = w.get('[data-testid="almacen-A01"]')
    expect(a01.find('[data-testid="principal"]').text()).toBe('Principal')
    expect(a01.find('[data-testid="desactivar-almacen-A01"]').exists()).toBe(false)
    expect(a01.find('[data-testid="renombrar-A01"]').exists()).toBe(true)
    // Un almacén adicional sí se desactiva.
    expect(w.find('[data-testid="desactivar-almacen-A02"]').exists()).toBe(true)
    expect(w.get('[data-testid="almacen-A02"]').find('[data-testid="principal"]').exists()).toBe(
      false,
    )
  })

  it('desactivar muestra las dependencias antes de confirmar y pide un motivo', async () => {
    responder((ruta, o) => {
      const body = o?.body as { confirmar?: boolean } | undefined
      if (ruta === '/sucursales/s1/desactivar' && body?.confirmar === false) return SIN_DEPENDENCIAS
      if (ruta === '/sucursales/s1/desactivar') return { id: 's1', activa: false }
    })
    const w = await montar()

    await w.get('[data-testid="desactivar-CENTRO"]').trigger('click')
    await flushPromises()
    // Primero solo pregunta: no se desactivó nada todavía.
    expect(apiMock).toHaveBeenCalledWith('/sucursales/s1/desactivar', {
      method: 'POST',
      body: { confirmar: false, motivo: null },
    })
    expect(enDocumento('dep-almacenes')?.textContent).toContain('A01 — Principal')
    expect(enDocumento('dep-almacenes')?.textContent).toContain('A02 — Bodega')
    expect(enDocumento('dep-usuarios')?.textContent).toContain('Ana')

    // Sin motivo no confirma.
    enDocumento('confirmar-baja')!.click()
    await flushPromises()
    expect(apiMock).not.toHaveBeenCalledWith(
      '/sucursales/s1/desactivar',
      expect.objectContaining({ body: expect.objectContaining({ confirmar: true }) }),
    )

    const motivo = enDocumento('baja-motivo') as HTMLTextAreaElement
    motivo.value = 'Cierre del local'
    motivo.dispatchEvent(new Event('input'))
    enDocumento('confirmar-baja')!.click()
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/sucursales/s1/desactivar', {
      method: 'POST',
      body: { confirmar: true, motivo: 'Cierre del local' },
    })
    expect(w.get('[data-testid="aviso-sucursales"]').text()).toContain('desactivada')
  })

  it('con pedidos pendientes avisa y no deja confirmar', async () => {
    responder((ruta, o) => {
      if (
        ruta === '/sucursales/s1/desactivar' &&
        (o?.body as { confirmar?: boolean } | undefined)?.confirmar === false
      )
        return { ...SIN_DEPENDENCIAS, pedidosPendientes: [PEDIDO] }
    })
    const w = await montar()
    await w.get('[data-testid="desactivar-CENTRO"]').trigger('click')
    await flushPromises()

    expect(enDocumento('dep-pedidos')?.textContent).toContain('CENTRO-0007')
    expect(enDocumento('aviso-pedidos')).not.toBeNull()
    expect((enDocumento('confirmar-baja') as HTMLButtonElement).disabled).toBe(true)
  })

  it('un 409 al confirmar muestra la lista de pedidos que lo impiden', async () => {
    responder((ruta, o) => {
      const body = o?.body as { confirmar?: boolean } | undefined
      if (ruta === '/sucursales/s1/desactivar' && body?.confirmar === false) return SIN_DEPENDENCIAS
      if (ruta === '/sucursales/s1/desactivar')
        return new ApiError({
          tipo: 'conflicto',
          status: 409,
          mensaje:
            'La sucursal tiene pedidos pendientes: entrégalos o cancélalos antes de desactivarla.',
          code: 'sucursal_con_pedidos_pendientes',
          cuerpo: { code: 'sucursal_con_pedidos_pendientes', pedidos: [PEDIDO] },
        })
    })
    const w = await montar()
    await w.get('[data-testid="desactivar-CENTRO"]').trigger('click')
    await flushPromises()
    const motivo = enDocumento('baja-motivo') as HTMLTextAreaElement
    motivo.value = 'Cierre del local'
    motivo.dispatchEvent(new Event('input'))
    enDocumento('confirmar-baja')!.click()
    await flushPromises()

    expect(enDocumento('dialogo-baja')?.textContent).toContain('pedidos pendientes')
    expect(enDocumento('dep-pedidos')?.textContent).toContain('CENTRO-0007')
    expect(w.find('[data-testid="aviso-sucursales"]').exists()).toBe(false)
  })

  it('crea una sucursal con los opcionales vacíos como null y sin encargado', async () => {
    responder((ruta, o) => {
      if (ruta === '/empresas/e1/sucursales' && o?.method === 'POST') return { ...CENTRO, id: 's2' }
    })
    const w = await montar()
    await w.get('[data-testid="nueva-sucursal"]').trigger('click')
    await flushPromises()

    const escribir = (testid: string, valor: string) => {
      const input = enDocumento(testid) as HTMLInputElement
      input.value = valor
      input.dispatchEvent(new Event('input'))
    }
    escribir('suc-abreviatura', 'norte')
    escribir('suc-nombre', 'Norte')
    await flushPromises()
    enDocumento('guardar-sucursal')!.click()
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/empresas/e1/sucursales', {
      method: 'POST',
      body: {
        abreviatura: 'NORTE',
        nombre: 'Norte',
        direccion: null,
        telefono: null,
        horario: null,
        mapaUrl: null,
        codigoPostal: null,
        encargadoId: null,
      },
    })
    expect(w.get('[data-testid="aviso-sucursales"]').text()).toContain('A01')
  })

  it('agrega un almacén y muestra el error de la API si el almacén tiene existencias', async () => {
    responder((ruta) => {
      if (ruta === '/sucursales/s1/almacenes') return { id: 'a3', codigo: 'A03' }
      if (ruta === '/almacenes/a2/desactivar')
        return new ApiError({
          tipo: 'conflicto',
          status: 409,
          mensaje: 'El almacén tiene existencias o apartados; muévelos antes de desactivarlo.',
          code: 'almacen_con_existencias',
        })
    })
    const w = await montar()
    await w.get('[data-testid="almacenes-CENTRO"]').trigger('click')

    await w.get('[data-testid="almacen-codigo"]').setValue('a03')
    await w.get('[data-testid="almacen-nombre"]').setValue('Mostrador')
    await w.get('[data-testid="agregar-almacen"]').trigger('submit')
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/sucursales/s1/almacenes', {
      method: 'POST',
      body: { codigo: 'A03', nombre: 'Mostrador' },
    })

    await w.get('[data-testid="desactivar-almacen-A02"]').trigger('click')
    await flushPromises()
    expect(w.get('[data-testid="almacenes"]').text()).toContain('existencias o apartados')
  })
})

describe('reglas de sucursales', () => {
  it('el A01 se desactiva solo con la sucursal inactiva; en una sucursal inactiva no se activa nada', () => {
    const a01 = { id: 'a1', codigo: 'A01', nombre: 'P', esPrincipal: true, activo: true }
    expect(accionesAlmacen(a01, true).desactivar).toBe(false)
    expect(accionesAlmacen(a01, false).desactivar).toBe(true)
    expect(accionesAlmacen({ ...a01, activo: false }, false).activar).toBe(false)
    expect(accionesAlmacen({ ...a01, activo: false }, true).activar).toBe(true)
  })

  it('cuerpoSucursal normaliza y pedidosDelConflicto tolera cuerpos sin pedidos', () => {
    expect(
      cuerpoSucursal({ ...SUCURSAL_VACIA, abreviatura: ' sur ', nombre: ' Sur ' }),
    ).toMatchObject({ abreviatura: 'SUR', nombre: 'Sur', telefono: null })
    expect(pedidosDelConflicto(undefined)).toEqual([])
    expect(pedidosDelConflicto({ pedidos: 'x' })).toEqual([])
    expect(pedidosDelConflicto({ pedidos: [PEDIDO] })).toEqual([PEDIDO])
  })
})
