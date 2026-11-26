import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter } from 'vue-router'

import { ApiError } from '@/api/http'
import { clabeValida, errorRfc } from '@/auth/validaciones'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import { primeVueOptions } from '@/plugins/primevue'
import { routes } from '@/router'
import RolesView from '../RolesView.vue'
import TiendaView from '../TiendaView.vue'
import UsuariosView from '../UsuariosView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

// jsdom no trae matchMedia (lo usan algunos componentes de PrimeVue).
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
const montar = (c: object) => {
  const w = mount(c, {
    global: {
      plugins: [
        [PrimeVue, primeVueOptions],
        createRouter({ history: createMemoryHistory(), routes }),
      ],
    },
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

describe('validaciones en vivo', () => {
  it('RFC por tipo de persona', () => {
    expect(errorRfc('FTO150312AB1', 'moral')).toBeUndefined()
    expect(errorRfc('FTO150312AB1', 'fisica')).toContain('13')
    expect(errorRfc('fto-mal', 'moral')).toContain('formato')
  })

  it('CLABE con dígito de control', () => {
    expect(clabeValida('032180000118359719')).toBe(true)
    expect(clabeValida('032180000118359710')).toBe(false)
  })
})

describe('Usuarios (ADM-007)', () => {
  const USUARIO = {
    id: 'u1',
    nombre: 'Ana',
    correo: 'ana@x.mx',
    rol: { id: 'r1', nombre: 'Administrador' },
    sucursal: null,
    activo: true,
    mfaHabilitado: true,
    ultimoAcceso: null,
  }

  it('crear muestra la contraseña temporal una vez con botón copiar', async () => {
    apiMock.mockImplementation((ruta, opciones) => {
      if (ruta === '/users' && (opciones as { method?: string })?.method === 'POST')
        return Promise.resolve({ contrasenaTemporal: 'Abc123def456' })
      if (String(ruta).startsWith('/users')) return Promise.resolve({ items: [USUARIO] })
      if (ruta === '/roles')
        return Promise.resolve([{ id: 'r1', nombre: 'Administrador', esSistema: true }])
      return Promise.resolve([])
    })
    const w = montar(UsuariosView)
    await flushPromises()
    await w.get('[data-testid="nuevo-usuario"]').trigger('click')
    await flushPromises()
    document.body.querySelector<HTMLButtonElement>('[data-testid="crear-usuario"]')!.click()
    await flushPromises()

    expect(document.body.querySelector('[data-testid="temporal"]')?.textContent).toContain(
      'Abc123def456',
    )
    expect(document.body.querySelector('[data-testid="copiar"]')).not.toBeNull()
  })

  it('el error ultimo_admin se explica en lenguaje claro', async () => {
    apiMock.mockImplementation((ruta) => {
      if (String(ruta).endsWith('/deactivate'))
        return Promise.reject(
          new ApiError({ tipo: 'conflicto', status: 409, mensaje: 'x', code: 'ultimo_admin' }),
        )
      if (String(ruta).startsWith('/users')) return Promise.resolve({ items: [USUARIO] })
      return Promise.resolve([])
    })
    const w = montar(UsuariosView)
    await flushPromises()
    await w.get('[data-testid="desactivar-ana@x.mx"]').trigger('click')
    await flushPromises()
    const confirmar = [...document.body.querySelectorAll('button')].find((b) =>
      b.textContent?.includes('Desactivar usuario'),
    )!
    confirmar.click()
    await flushPromises()

    expect(w.get('[data-testid="aviso"]').text()).toContain('último Administrador activo')
  })
})

describe('Roles (ADM-008)', () => {
  const ROLES = [
    { id: 'a', nombre: 'Administrador', esSistema: true, permisos: ['pedidos.ver'], usuarios: 1 },
    { id: 'v', nombre: 'Vendedor', esSistema: false, permisos: ['pedidos.ver'], usuarios: 2 },
  ]
  const PERMISOS = [
    { clave: 'pedidos.ver', descripcion: 'Ver pedidos' },
    { clave: 'productos.ver', descripcion: 'Ver productos' },
  ]

  it('el Administrador se ve en solo lectura y guardar sin cambios no llama a la API', async () => {
    apiMock.mockImplementation((ruta) => Promise.resolve(ruta === '/permisos' ? PERMISOS : ROLES))
    const w = montar(RolesView)
    await flushPromises()

    expect(w.find('[data-testid="solo-lectura"]').exists()).toBe(true)
    await w.get('[data-testid="rol-Vendedor"]').trigger('click')
    expect(w.get('[data-testid="guardar-permisos"]').attributes('disabled')).toBeDefined()
    expect(apiMock).not.toHaveBeenCalledWith(
      expect.stringContaining('/permissions'),
      expect.anything(),
    )
  })
})

describe('Tienda (ADM-028)', () => {
  const TIENDA = {
    tiendaAbierta: true,
    mensajeCerrada: null,
    spei: null,
    whatsappPedidos: null,
    umbralPocasExistencias: 5,
    limitePedidosPorIp: 20,
    metodosPago: [
      { clave: 'efectivo_mostrador', nombre: 'Efectivo', activo: true, vencimientoMinutos: 1440 },
    ],
    modificado: { updatedAt: '2026-11-26T10:00:00Z', updatedBy: 'ana@x.mx' },
  }

  it('valida la CLABE en vivo y explica que no puede quedar sin métodos', async () => {
    apiMock.mockResolvedValue(structuredClone(TIENDA))
    const w = montar(TiendaView)
    await flushPromises()

    await w.get('[data-testid="clabe"]').setValue('032180000118359710')
    expect(w.get('[data-testid="error-clabe"]').text()).toContain('dígito de control')

    await w.get('[data-testid="metodo-efectivo_mostrador"] input').setValue(false)
    expect(w.find('[data-testid="sin-metodos"]').exists()).toBe(true)
    await w.get('form').trigger('submit')
    expect(apiMock).toHaveBeenCalledTimes(1)
  })
})

describe('Modificado por (ADM-012)', () => {
  it('muestra quién y cuándo', () => {
    const w = mount(ModificadoPor, {
      props: { modificado: { updatedAt: '2026-11-26T10:00:00Z', updatedBy: 'ana@x.mx' } },
    })
    expect(w.text()).toContain('ana@x.mx')
  })
})
