import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'

import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import type { ProductoDetalle } from '@/components/productos/tipos'
import ProductoView from '../ProductoView.vue'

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

// jsdom no trae matchMedia ni ResizeObserver (los usan Dialog, Select y Textarea de PrimeVue).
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
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
} as unknown as typeof ResizeObserver

const modificado = { updatedAt: '2026-11-25T00:00:00Z', updatedBy: 'admin' }
const CATEGORIAS = [
  {
    id: 'c1',
    nombre: 'Herramienta manual',
    activa: true,
    claveProdServSugerida: '27111600',
    unidadMedidaSugeridaId: 'u1',
    objetoImpuestoSugerido: '02',
    tasaIvaSugerida: 0.16,
  },
  {
    id: 'c2',
    nombre: 'Tornillería',
    activa: true,
    claveProdServSugerida: null,
    unidadMedidaSugeridaId: null,
    objetoImpuestoSugerido: null,
    tasaIvaSugerida: null,
  },
]
const MARCAS = [
  { id: 'm1', nombre: 'Truper', activa: true },
  { id: 'm2', nombre: 'Pretul', activa: true },
]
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
]
const BORRADOR: ProductoDetalle = {
  id: 'p1',
  sku: 'P-000124',
  codigoBarras: null,
  nombre: 'Pinzas de presión',
  slug: 'pinzas-de-presion',
  estado: 'borrador',
  descripcionCorta: null,
  descripcion: null,
  precio: null,
  claveProdServ: null,
  unidadMedidaId: null,
  objetoImpuesto: null,
  tasaIva: null,
  venderEnLinea: true,
  publishedAt: null,
  categorias: [],
  marcas: [],
  imagenes: [
    {
      id: 'i1',
      imagenClave: 'productos/i1',
      textoAlternativo: 'Pinzas de presión',
      orden: 1,
      esPrincipal: true,
      ancho: 1000,
      alto: 1000,
    },
  ],
  faltantes: ['precio', 'categoriaPrincipal', 'claveProdServ', 'unidadMedida', 'objetoImpuesto'],
  modificado,
}
/** Borrador con categoría y datos SAT: se puede guardar tal cual. */
const COMPLETO: ProductoDetalle = {
  ...BORRADOR,
  precio: 189,
  claveProdServ: '27111600',
  unidadMedidaId: 'u1',
  objetoImpuesto: '02',
  tasaIva: 0.16,
  categorias: [{ id: 'c1', nombre: 'Herramienta manual', esPrincipal: true, activa: true }],
  faltantes: [],
}

let rutas: Record<string, (body?: unknown) => unknown>

function responder() {
  rutas = {
    'GET /products/p1': () => BORRADOR,
    'GET /categories': () => CATEGORIAS,
    'GET /marcas': () => MARCAS,
    'GET /unidades-medida': () => UNIDADES,
    'GET /catalogos/sat/prod-serv': () => [
      { clave: '27111600', descripcion: 'Herramientas de mano' },
    ],
  }
  apiMock.mockImplementation(async (ruta, o) => {
    const clave = `${o?.method ?? 'GET'} ${ruta.split('?')[0]}`
    const r = rutas[clave]
    if (!r) throw new Error(`Sin respuesta de prueba para ${clave}`)
    return r(o?.body)
  })
}

async function montar(detalle: ProductoDetalle = BORRADOR) {
  rutas['GET /products/p1'] = () => detalle
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/productos', name: 'productos', component: { template: '<p>Lista</p>' } },
      { path: '/productos/:id', name: 'producto', component: ProductoView },
    ],
  })
  await router.push('/productos/p1')
  const wrapper = mount(RouterView, {
    attachTo: document.body,
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
  })
  await flushPromises()
  return { wrapper, router }
}

type Montado = VueWrapper

/** Cambia el valor de un componente de PrimeVue (Select, MultiSelect, InputNumber) por su testid. */
async function elegir(w: Montado, testid: string, valor: unknown) {
  ;(w.findComponent(`[data-testid="${testid}"]`) as VueWrapper).vm.$emit('update:modelValue', valor)
  await flushPromises()
}

const llamadas = (metodo: string, ruta: string) =>
  apiMock.mock.calls.filter(([r, o]) => r === ruta && (o?.method ?? 'GET') === metodo)
const cuerpoPut = () =>
  llamadas('PUT', '/products/p1').slice(-1)[0]?.[1]?.body as Record<string, unknown>
const confirmar = () =>
  document.querySelector<HTMLButtonElement>('[data-testid="confirmar-accion-boton"]')!.click()

enableAutoUnmount(afterEach)

describe('Producto: formulario completo (ADM-023)', () => {
  beforeEach(() => {
    document.body.innerHTML = ''
    apiMock.mockReset()
    responder()
  })

  it('muestra SKU, estado y los datos cargados; las descripciones llevan contador', async () => {
    const { wrapper } = await montar({ ...COMPLETO, descripcionCorta: 'Mango de fibra' })

    expect(wrapper.get('h1').text()).toBe('Pinzas de presión')
    expect(wrapper.get('[data-testid="sku"]').text()).toContain('P-000124')
    expect(wrapper.get('[data-estado="producto.borrador"]').text()).toContain('Borrador')
    expect(wrapper.get<HTMLInputElement>('[data-testid="campo-nombre"]').element.value).toBe(
      'Pinzas de presión',
    )
    expect(wrapper.get('[data-testid="contador-descripcionCorta"]').text()).toContain('14/160')
    await wrapper.get('[data-testid="campo-descripcion"]').setValue('Cabeza forjada')
    expect(wrapper.get('[data-testid="contador-descripcion"]').text()).toContain('14/5000')
    // La clave SAT se describe con el catálogo.
    expect(wrapper.get<HTMLInputElement>('#campo-claveProdServ').element.value).toContain(
      '27111600 — Herramientas de mano',
    )
  })

  it('al elegir la categoría queda como principal y copia sus datos SAT a los campos vacíos', async () => {
    const { wrapper } = await montar()
    await elegir(wrapper, 'campo-categoriaIds', ['c1'])

    expect(wrapper.get('[data-testid="sugerencia"]').text()).toContain('«Herramienta manual»')
    expect(wrapper.get('[data-testid="sugerencia-copiada"]').text()).toContain(
      'clave producto/servicio, unidad de medida, objeto de impuesto, tasa de IVA',
    )

    rutas['PUT /products/p1'] = () => COMPLETO
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(cuerpoPut()).toMatchObject({
      categoriaIds: ['c1'],
      categoriaPrincipalId: 'c1',
      claveProdServ: '27111600',
      unidadMedidaId: 'u1',
      objetoImpuesto: '02',
      tasaIva: 0.16,
      marcaIds: [],
    })
    expect(wrapper.get('[data-testid="exito"]').text()).toContain('Guardamos los cambios.')
  })

  it('la sugerencia no pisa los datos SAT que ya tienen valor', async () => {
    const { wrapper } = await montar({ ...BORRADOR, objetoImpuesto: '03', tasaIva: 0.08 })
    await elegir(wrapper, 'campo-categoriaIds', ['c1'])

    rutas['PUT /products/p1'] = () => COMPLETO
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(cuerpoPut()).toMatchObject({ objetoImpuesto: '03', tasaIva: 0.08 })
  })

  it('el precio se captura con IVA y muestra el desglose informativo', async () => {
    const { wrapper } = await montar(COMPLETO)
    await elegir(wrapper, 'campo-precio', 116)

    const desglose = wrapper.get('[data-testid="desglose"]').text()
    expect(desglose).toContain('$100.00')
    expect(desglose).toContain('16 %')
    expect(desglose).toContain('$16.00')

    await elegir(wrapper, 'campo-objetoImpuesto', '01')
    expect(wrapper.get('[data-testid="desglose"]').text()).toContain('Sin IVA')
  })

  it('sin categoría no llama a la API y explica el error junto al campo', async () => {
    const { wrapper } = await montar()
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-categoriaIds"]').text()).toBe(
      'Elige al menos una categoría.',
    )
    expect(wrapper.get('[data-testid="resumen-errores"]').text()).toContain('Categorías')
    expect(llamadas('PUT', '/products/p1')).toHaveLength(0)
  })

  it('un código de barras con dígito verificador inválido se rechaza en el navegador', async () => {
    const { wrapper } = await montar(COMPLETO)
    await wrapper.get('[data-testid="campo-codigoBarras"]').setValue('7501234567891')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-codigoBarras"]').text()).toContain('EAN-13')
    expect(llamadas('PUT', '/products/p1')).toHaveLength(0)

    rutas['PUT /products/p1'] = () => COMPLETO
    await wrapper.get('[data-testid="campo-codigoBarras"]').setValue('7501234567893')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(cuerpoPut()).toMatchObject({ codigoBarras: '7501234567893' })
  })

  it('los errores 400 de la API se muestran junto a cada campo y en el resumen', async () => {
    rutas['PUT /products/p1'] = () => {
      throw new ApiError({
        tipo: 'validacion',
        status: 400,
        mensaje: 'Hay datos por corregir.',
        campos: {
          precio: ['El precio (con IVA) debe ser mayor que 0 y con máximo 2 decimales.'],
          claveProdServ: ['La clave producto/servicio no está en el catálogo del SAT.'],
        },
      })
    }
    const { wrapper } = await montar(COMPLETO)
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-precio"]').text()).toContain('mayor que 0')
    expect(wrapper.get('[data-testid="error-claveProdServ"]').text()).toContain('catálogo del SAT')
    const resumen = wrapper.get('[data-testid="resumen-errores"]')
    expect(resumen.text()).toContain('Precio con IVA')
    expect(resumen.find('a[href="#campo-claveProdServ"]').exists()).toBe(true)
  })

  it('un 409 codigo_barras_duplicado se muestra junto al código de barras', async () => {
    rutas['PUT /products/p1'] = () => {
      throw new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'Ese código de barras ya es de otro producto.',
        code: 'codigo_barras_duplicado',
      })
    }
    const { wrapper } = await montar({ ...COMPLETO, codigoBarras: '7501234567893' })
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="error-codigoBarras"]').text()).toBe(
      'Ese código de barras ya es de otro producto.',
    )
  })

  it('Publicar con 409 producto_incompleto muestra los faltantes y lleva al campo', async () => {
    rutas['POST /products/p1/publish'] = () => {
      throw new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'Faltan datos para publicar el producto.',
        code: 'producto_incompleto',
        cuerpo: { faltantes: ['precio', 'claveProdServ', 'categoriaPrincipal', 'imagenPrincipal'] },
      })
    }
    const { wrapper } = await montar()
    await wrapper.get('[data-testid="publicar"]').trigger('click')
    await flushPromises()

    const lista = wrapper.get('[data-testid="faltantes"]')
    expect(lista.text()).toContain('No se puede publicar «Pinzas de presión». Le falta:')
    expect(lista.get('[data-testid="faltante-precio"]').text()).toContain('Precio')
    expect(lista.get('[data-testid="faltante-claveProdServ"]').text()).toContain(
      'Clave producto/servicio SAT',
    )
    expect(lista.get('[data-testid="faltante-categoriaPrincipal"]').text()).toContain(
      'elige una categoría para sugerir los datos SAT',
    )
    expect(lista.get('[data-testid="faltante-imagenPrincipal"]').text()).toContain(
      'Imagen principal',
    )
    // El campo que falta queda marcado junto al campo.
    expect(wrapper.get('[data-testid="error-precio"]').text()).toBe('Falta para publicar.')
    expect(wrapper.get('[data-testid="error-claveProdServ"]').text()).toBe('Falta para publicar.')

    await lista.get('[data-testid="faltante-precio"] a').trigger('click')
    expect(document.activeElement?.id).toBe('campo-precio')
    // Sin categorías, el faltante de la principal lleva al selector de categorías.
    await lista.get('[data-testid="faltante-categoriaPrincipal"] a').trigger('click')
    expect(document.activeElement?.id).toBe('campo-categoriaIds')
    await lista.get('[data-testid="faltante-imagenPrincipal"] a').trigger('click')
    expect(document.activeElement?.id).toBe('campo-imagenes')
  })

  it('Publicar guarda antes los cambios pendientes y luego publica', async () => {
    rutas['PUT /products/p1'] = () => COMPLETO
    rutas['POST /products/p1/publish'] = () => ({ ...COMPLETO, estado: 'publicado' })
    const { wrapper } = await montar(COMPLETO)
    await wrapper.get('[data-testid="campo-nombre"]').setValue('Pinzas de presión 10"')
    await wrapper.get('[data-testid="publicar"]').trigger('click')
    await flushPromises()

    const orden = apiMock.mock.calls.map(([r, o]) => `${o?.method ?? 'GET'} ${r}`)
    expect(orden.indexOf('PUT /products/p1')).toBeLessThan(
      orden.indexOf('POST /products/p1/publish'),
    )
    expect(cuerpoPut()).toMatchObject({ nombre: 'Pinzas de presión 10"' })
    expect(wrapper.find('[data-estado="producto.publicado"]').exists()).toBe(true)
    expect(wrapper.get('[data-testid="exito"]').text()).toContain('ya se ve en la tienda')
    expect(wrapper.find('[data-testid="desactivar"]').exists()).toBe(true)
  })

  it('desactivar pide confirmación; después se puede reactivar', async () => {
    rutas['POST /products/p1/deactivate'] = () => ({ ...COMPLETO, estado: 'inactivo' })
    const { wrapper } = await montar({ ...COMPLETO, estado: 'publicado' })
    await wrapper.get('[data-testid="desactivar"]').trigger('click')
    await flushPromises()

    expect(document.body.textContent).toContain('¿Desactivar Pinzas de presión?')
    expect(llamadas('POST', '/products/p1/deactivate')).toHaveLength(0)
    confirmar()
    await flushPromises()

    expect(llamadas('POST', '/products/p1/deactivate')).toHaveLength(1)
    expect(wrapper.find('[data-estado="producto.inactivo"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="activar"]').exists()).toBe(true)
  })

  it('reactivar un producto incompleto también muestra los faltantes', async () => {
    rutas['POST /products/p1/activate'] = () => {
      throw new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'Faltan datos para publicar el producto.',
        code: 'producto_incompleto',
        cuerpo: { faltantes: ['unidadMedida'] },
      })
    }
    const { wrapper } = await montar({ ...COMPLETO, estado: 'inactivo', unidadMedidaId: null })
    await wrapper.get('[data-testid="activar"]').trigger('click')
    await flushPromises()

    expect(wrapper.get('[data-testid="faltante-unidadMedida"]').text()).toContain(
      'Unidad de medida',
    )
    expect(wrapper.get('[data-testid="error-unidadMedidaId"]').text()).toBe('Falta para publicar.')
  })

  it('descartar el borrador pide confirmación, lo borra y vuelve a la lista', async () => {
    rutas['DELETE /products/p1'] = () => undefined
    const { wrapper, router } = await montar()
    await wrapper.get('[data-testid="descartar"]').trigger('click')
    await flushPromises()
    expect(llamadas('DELETE', '/products/p1')).toHaveLength(0)

    confirmar()
    await flushPromises()
    expect(llamadas('DELETE', '/products/p1')).toHaveLength(1)
    expect(router.currentRoute.value.name).toBe('productos')
  })

  it('si el borrador ya está en pedidos, explica por qué no se descarta', async () => {
    rutas['DELETE /products/p1'] = () => {
      throw new ApiError({
        tipo: 'conflicto',
        status: 409,
        mensaje: 'El producto aparece en pedidos y no se puede borrar.',
        code: 'producto_con_pedidos',
      })
    }
    const { wrapper, router } = await montar()
    await wrapper.get('[data-testid="descartar"]').trigger('click')
    await flushPromises()
    confirmar()
    await flushPromises()

    expect(wrapper.get('[data-testid="error-acciones"]').text()).toContain('aparece en pedidos')
    expect(router.currentRoute.value.name).toBe('producto')
  })

  it('un producto que no existe muestra el aviso', async () => {
    rutas['GET /products/p1'] = () => {
      throw new ApiError({ tipo: 'no-encontrado', status: 404, mensaje: 'El producto no existe.' })
    }
    const router = createRouter({
      history: createMemoryHistory(),
      routes: [
        { path: '/productos', name: 'productos', component: { template: '<p />' } },
        { path: '/productos/:id', component: ProductoView },
      ],
    })
    await router.push('/productos/p1')
    const wrapper = mount(RouterView, {
      attachTo: document.body,
      global: { plugins: [[PrimeVue, primeVueOptions], router] },
    })
    await flushPromises()

    expect(wrapper.text()).toContain('Este producto no existe')
  })
})
