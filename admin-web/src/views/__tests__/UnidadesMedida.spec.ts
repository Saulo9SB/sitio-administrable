import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import UnidadesMedidaView from '../UnidadesMedidaView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))
vi.mock('@primeuix/themes', async (original) => ({
  ...(await original<typeof import('@primeuix/themes')>()),
  updatePreset: vi.fn<() => void>(),
}))

const modificado = { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'system' }
const UNIDADES = [
  {
    id: 'u1',
    clave: 'PZA',
    nombre: 'Pieza',
    abreviatura: 'pza',
    nombrePlural: 'piezas',
    claveUnidadSat: 'H87',
    aceptaDecimales: false,
    decimales: 0,
    cantidadMinima: 1,
    incremento: 1,
    activa: true,
    modificado,
  },
  {
    id: 'u2',
    clave: 'MTR',
    nombre: 'Metro',
    abreviatura: 'm',
    nombrePlural: null,
    claveUnidadSat: 'MTR',
    aceptaDecimales: true,
    decimales: 2,
    cantidadMinima: 0.5,
    incremento: 0.1,
    activa: true,
    modificado,
  },
]

async function montar() {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/', component: UnidadesMedidaView }],
  })
  await router.push('/')
  const wrapper = mount(RouterView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  return wrapper
}

async function abrirNueva(wrapper: Awaited<ReturnType<typeof montar>>) {
  await wrapper.get('[data-testid="nueva-unidad"]').trigger('click')
  await flushPromises()
}

const decimales = () =>
  document.querySelector<HTMLInputElement>('[data-testid="campo-decimales"] input')!
const interruptor = () =>
  document.querySelector<HTMLInputElement>('[data-testid="campo-acepta-decimales"] input')!

describe('Unidades de medida (ADM-019)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    apiMock.mockResolvedValue(UNIDADES)
  })

  it('lista las unidades y filtra con la búsqueda', async () => {
    const wrapper = await montar()
    const tabla = () => wrapper.get('[data-testid="tabla-unidades-medida"]').text()
    expect(tabla()).toContain('Pieza')

    await wrapper.get('[data-testid="buscar"]').setValue('met')
    expect(tabla()).not.toContain('Pieza')
    expect(tabla()).toContain('Metro')
  })

  it('sin "Acepta decimales", Decimales está deshabilitado; al encenderlo se habilita', async () => {
    const wrapper = await montar()
    await abrirNueva(wrapper)

    expect(decimales().disabled).toBe(true)

    interruptor().click()
    await flushPromises()
    expect(decimales().disabled).toBe(false)

    interruptor().click()
    await flushPromises()
    expect(decimales().disabled).toBe(true)
    expect(decimales().value).toBe('0')
  })

  it('al editar una unidad con decimales, Decimales llega habilitado y la clave bloqueada', async () => {
    const wrapper = await montar()
    await wrapper.get('[aria-label="Editar Metro"]').trigger('click')
    await flushPromises()

    expect(decimales().disabled).toBe(false)
    expect(document.querySelector<HTMLInputElement>('[data-testid="campo-clave"]')!.disabled).toBe(
      true,
    )
  })

  it('un 409 unidad_duplicada muestra el mensaje de la API', async () => {
    const wrapper = await montar()
    await abrirNueva(wrapper)
    const escribir = (id: string, valor: string) => {
      const input = document.querySelector<HTMLInputElement>(`[data-testid="${id}"]`)!
      input.value = valor
      input.dispatchEvent(new Event('input'))
    }
    escribir('campo-clave', 'PZA')
    escribir('campo-nombre', 'Pieza')
    escribir('campo-abreviatura', 'pza')
    escribir('campo-clave-sat', 'H87')
    await flushPromises()

    apiMock.mockRejectedValueOnce(
      new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'Ya existe una unidad con esa clave.',
        code: 'unidad_duplicada',
      }),
    )
    document.querySelector<HTMLButtonElement>('[data-testid="guardar-unidad"]')!.click()
    await flushPromises()

    expect(document.body.textContent).toContain('Ya existe una unidad con esa clave.')
    expect(apiMock).toHaveBeenCalledWith(
      '/unidades-medida',
      expect.objectContaining({
        method: 'POST',
        body: expect.objectContaining({ clave: 'PZA', nombrePlural: null }),
      }),
    )
  })

  it('desactivar pide confirmación antes de llamar a la API', async () => {
    const wrapper = await montar()
    await wrapper.get('[data-testid="estado-PZA"]').trigger('click')
    await flushPromises()

    expect(document.body.textContent).toContain('¿Desactivar Pieza?')
    expect(apiMock).not.toHaveBeenCalledWith('/unidades-medida/u1/estatus', expect.anything())
  })
})
