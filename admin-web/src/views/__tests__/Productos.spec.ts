import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { primeVueOptions } from '@/plugins/primevue'
import {
  aParametros,
  aQuery,
  esCodigoBarras,
  leerFiltros,
  productoDelCodigo,
  type ProductoResumen,
} from '@/components/productos/lista'
import ProductosView from '../ProductosView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

// jsdom no trae matchMedia (lo usa el Dialog del alta rápida).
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

const MARTILLO: ProductoResumen = {
  id: '11111111-1111-1111-1111-111111111111',
  sku: 'P-000001',
  codigoBarras: '7501234567890',
  nombre: 'Martillo de uña',
  estado: 'publicado',
  precio: 189,
  imagenPrincipal: 'productos/martillo',
  categoriaPrincipalId: null,
  categoriaPrincipal: 'Herramienta manual',
  disponible: 12,
  faltantes: [],
  updatedAt: '2026-12-04T00:00:00Z',
}
const PINZA: ProductoResumen = {
  ...MARTILLO,
  id: '22222222-2222-2222-2222-222222222222',
  sku: 'P-000002',
  codigoBarras: '75012345678901',
  nombre: 'Pinza de electricista',
  estado: 'borrador',
  precio: null,
  disponible: 0,
  faltantes: ['precio', 'claveProdServ'],
}

const pagina = (items: ProductoResumen[]) => ({
  items,
  total: items.length,
  numeroPagina: 1,
  tamano: 25,
})

async function montar(url = '/productos') {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/productos', name: 'productos', component: ProductosView },
      { path: '/productos/:id', name: 'producto', component: { template: '<p>detalle</p>' } },
    ],
  })
  await router.push(url)
  const wrapper = mount(RouterView, {
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
    attachTo: document.body,
  })
  await flushPromises()
  return { wrapper, router }
}

/** Lista por omisión y catálogos vacíos; cada prueba puede responder otras rutas. */
function apiCon(lista: (ruta: string) => unknown = () => pagina([MARTILLO, PINZA])) {
  apiMock.mockImplementation((ruta) => {
    const r = ruta as string
    if (r === '/categories' || r === '/marcas') return Promise.resolve([])
    if (r.startsWith('/products?')) return Promise.resolve(lista(r))
    return Promise.resolve(undefined)
  })
}

describe('Productos: lista y lector (ADM-021)', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('lista los productos con agotado y cuántos datos les faltan', async () => {
    apiCon()
    const { wrapper } = await montar()
    const tabla = wrapper.get('[data-testid="tabla-productos"]')
    expect(tabla.text()).toContain('Martillo de uña')
    expect(tabla.text()).toContain('$189.00')
    expect(tabla.text()).toContain('Agotado')
    expect(
      tabla.find('[aria-label="Le falta: Precio, Clave producto/servicio SAT"]').exists(),
    ).toBe(true)
    expect(apiMock).toHaveBeenCalledWith('/products?pagina=1&tamano=25')
    wrapper.unmount()
  })

  it('los filtros salen de la URL: "le falta…" y pocas existencias', async () => {
    apiCon()
    const { wrapper } = await montar('/productos?falta=precio&existencias=pocas&estado=x')
    expect(apiMock).toHaveBeenCalledWith('/products?falta=precio&pocas=true&pagina=1&tamano=25')
    expect(wrapper.find('[data-testid="limpiar"]').exists()).toBe(true)
    wrapper.unmount()
  })

  it('escanear un código existente abre el producto', async () => {
    apiCon()
    const { wrapper, router } = await montar()
    const campo = wrapper.get('[data-testid="buscar"]')
    await campo.setValue('7501234567890')
    await campo.trigger('keydown', { key: 'Enter' })
    await flushPromises()

    expect(apiMock).toHaveBeenCalledWith('/products?q=7501234567890&pagina=1&tamano=25')
    expect(router.currentRoute.value.name).toBe('producto')
    expect(router.currentRoute.value.params.id).toBe(MARTILLO.id)
    wrapper.unmount()
  })

  it('un código que solo coincide en parte no abre otro producto: ofrece el alta rápida', async () => {
    // La API busca por "contiene": 75012345678901 (PINZA) contiene 7501234567890 pero no es igual.
    apiCon((r) => (r.includes('q=750123456789') ? pagina([PINZA]) : pagina([MARTILLO, PINZA])))
    const { wrapper, router } = await montar()
    const campo = wrapper.get('[data-testid="buscar"]')
    await campo.setValue('750123456789')
    await campo.trigger('keydown', { key: 'Enter' })
    await flushPromises()

    expect(router.currentRoute.value.name).toBe('productos')
    expect(wrapper.get('[data-testid="codigo-sin-producto"]').text()).toContain('750123456789')

    expect(document.querySelector('[data-testid="alta-rapida"]')).toBeNull()
    await wrapper.get('[data-testid="alta-desde-codigo"]').trigger('click')
    await flushPromises()
    expect(document.querySelector('[data-testid="alta-rapida"]')).not.toBeNull()
    wrapper.unmount()
  })

  it('sin resultados con filtros sugiere limpiarlos', async () => {
    apiCon(() => pagina([]))
    const { wrapper } = await montar('/productos?q=xyz')
    expect(wrapper.get('[data-testid="sin-productos"]').text()).toContain(
      'Ningún producto coincide',
    )
    wrapper.unmount()
  })
})

describe('Productos: filtros en la URL', () => {
  it('ignora valores inválidos y usa los de omisión', () => {
    const f = leerFiltros({ estado: 'otro', falta: 'nada', categoria: 'no-uuid', pagina: '-2' })
    expect(f).toMatchObject({
      estado: null,
      falta: null,
      categoria: null,
      pagina: 1,
      tamano: 25,
    })
  })

  it('la URL solo lleva lo que difiere de la omisión', () => {
    const f = leerFiltros({ q: ' martillo ', existencias: 'agotado' })
    expect(aQuery(f)).toEqual({ q: 'martillo', existencias: 'agotado' })
    expect(aParametros(f).toString()).toBe('q=martillo&agotado=true&pagina=1&tamano=25')
  })

  it('reconoce códigos de barras de 8, 12, 13 y 14 dígitos', () => {
    expect(
      ['12345678', '123456789012', '7501234567890', '75012345678901'].map(esCodigoBarras),
    ).toEqual([true, true, true, true])
    expect(['1234567', 'P-000001', 'martillo', '123456789'].map(esCodigoBarras)).toEqual([
      false,
      false,
      false,
      false,
    ])
  })

  it('solo abre el producto con el código exacto', () => {
    expect(productoDelCodigo('7501234567890', [PINZA, MARTILLO])?.id).toBe(MARTILLO.id)
    expect(productoDelCodigo('750123456789', [PINZA])).toBeNull()
  })
})
