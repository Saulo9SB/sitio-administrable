import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import AutoComplete from 'primevue/autocomplete'
import { defineComponent, h, ref } from 'vue'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import TiposVentaView from '@/views/TiposVentaView.vue'
import BuscadorSat from '../BuscadorSat.vue'
import SelectorCodigoPostal, { type Domicilio } from '../SelectorCodigoPostal.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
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

const montados: VueWrapper[] = []
const montar = (c: object, props: Record<string, unknown> = {}) => {
  const w = mount(c, {
    props,
    global: { plugins: [[PrimeVue, primeVueOptions]] },
    attachTo: document.body,
  })
  montados.push(w)
  return w
}

beforeEach(() => {
  setActivePinia(createPinia())
  apiMock.mockReset()
})
afterEach(() => {
  while (montados.length) montados.pop()!.unmount()
})

const CP_37000 = {
  cp: '37000',
  municipio: 'León',
  estado: 'Guanajuato',
  ciudad: 'León de los Aldama',
  colonias: [
    { asentamiento: 'Barrio Arriba', tipo: 'Barrio' },
    { asentamiento: 'León de los Aldama Centro', tipo: 'Colonia' },
  ],
}

/** Envuelve el selector con un v-model real para ver cómo cambia el domicilio. */
function conDomicilio(inicial: Domicilio) {
  const domicilio = ref<Domicilio>(inicial)
  const Envoltura = defineComponent({
    setup: () => () =>
      h(SelectorCodigoPostal, {
        modelValue: domicilio.value,
        'onUpdate:modelValue': (v: Domicilio) => (domicilio.value = v),
      }),
  })
  return { w: montar(Envoltura), domicilio }
}

describe('buscador SAT (ADM-011)', () => {
  it('espera 300 ms entre teclas, pide desde 2 caracteres y busca en el catálogo elegido', async () => {
    apiMock.mockResolvedValue([{ clave: '27111600', descripcion: 'Herramientas manuales' }])
    const w = montar(BuscadorSat, { catalogo: 'prod-serv' })
    const ac = w.findComponent(AutoComplete)
    expect(ac.props('delay')).toBe(300)
    expect(ac.props('minLength')).toBe(2)
    ac.vm.$emit('complete', { query: 'martíllo', originalEvent: new Event('input') })
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/catalogos/sat/prod-serv?q=mart%C3%ADllo')
    expect(ac.props('suggestions')).toEqual([
      { clave: '27111600', descripcion: 'Herramientas manuales' },
    ])
  })

  it('si la API falla, avisa sin romper el formulario', async () => {
    apiMock.mockRejectedValue(new ApiError({ tipo: 'red', status: 0, mensaje: 'Sin conexión' }))
    const w = montar(BuscadorSat, { catalogo: 'unidades' })
    w.findComponent(AutoComplete).vm.$emit('complete', {
      query: 'kil',
      originalEvent: new Event('input'),
    })
    await flushPromises()
    expect(w.get('[role="alert"]').text()).toContain('No se pudo buscar')
  })
})

describe('selector CP → colonia (ADM-011)', () => {
  it('al completar el CP llena estado y municipio y lista las colonias', async () => {
    apiMock.mockResolvedValue(CP_37000)
    const { w, domicilio } = conDomicilio({ codigoPostal: '', colonia: '', ciudad: '', estado: '' })
    await w.get('[data-testid="cp"]').setValue('37 000')
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/catalogos/cp/37000')
    expect(domicilio.value).toMatchObject({
      codigoPostal: '37000',
      estado: 'Guanajuato',
      ciudad: 'León',
    })
  })

  it('"Otra…" habilita escribir la colonia a mano', async () => {
    apiMock.mockResolvedValue(CP_37000)
    const { w, domicilio } = conDomicilio({ codigoPostal: '', colonia: '', ciudad: '', estado: '' })
    await w.get('[data-testid="cp"]').setValue('37000')
    await flushPromises()
    expect(w.find('[data-testid="colonia-otra"]').exists()).toBe(false)
    w.findComponent({ name: 'Select' }).vm.$emit('update:modelValue', '__otra__')
    await flushPromises()
    await w.get('[data-testid="colonia-otra"]').setValue('Fraccionamiento Nuevo')
    expect(domicilio.value.colonia).toBe('Fraccionamiento Nuevo')
  })

  it('un CP que no está en el catálogo muestra "C.P. no encontrado"', async () => {
    apiMock.mockRejectedValue(
      new ApiError({ tipo: 'no-encontrado', status: 404, mensaje: 'No existe' }),
    )
    const { w } = conDomicilio({ codigoPostal: '', colonia: '', ciudad: '', estado: '' })
    await w.get('[data-testid="cp"]').setValue('99999')
    await flushPromises()
    expect(w.get('[data-testid="cp-error"]').text()).toContain('C.P. no encontrado')
  })
})

describe('tipos de venta (ADM-038)', () => {
  it('Contado por omisión; Crédito en solo lectura con "Próximamente"', async () => {
    apiMock.mockResolvedValue([
      {
        id: '1',
        clave: 'CONT',
        nombre: 'Contado',
        esCredito: false,
        diasCredito: 0,
        metodoPagoSat: 'PUE',
        formaPagoSat: null,
        activo: true,
        porOmision: true,
      },
      {
        id: '2',
        clave: 'CRED30',
        nombre: 'Crédito 30 días',
        esCredito: true,
        diasCredito: 30,
        metodoPagoSat: 'PPD',
        formaPagoSat: '99',
        activo: false,
        porOmision: false,
      },
    ])
    const w = montar(TiposVentaView)
    await flushPromises()
    expect(apiMock).toHaveBeenCalledWith('/sale-types')
    expect(w.get('[data-testid="tipo-CONT"]').text()).toContain('Por omisión')
    expect(w.get('[data-testid="tipo-CRED30"] [data-testid="proximamente"]').text()).toBe(
      'Próximamente',
    )
    expect(w.get('[data-testid="tipo-CRED30"]').find('button').exists()).toBe(false)
  })
})
