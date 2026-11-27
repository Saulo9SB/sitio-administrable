import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory } from 'vue-router'

import App from '@/App.vue'
import { ApiError } from '@/api/http'
import { reglaContrasena } from '@/auth/contrasena'
import { primeVueOptions } from '@/plugins/primevue'
import { crearRouter } from '@/router'

// jsdom no trae matchMedia; lo usa el Select de PrimeVue (p. ej. en la lista de pedidos, ADM-030).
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

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

const SESION = {
  id: 'u1',
  nombre: 'Ana',
  correo: 'ana@negocio.mx',
  rol: 'Administrador',
  esAdministrador: true,
  sucursalId: null,
  sucursalNombre: null,
  debeCambiarContrasena: false,
  mfaHabilitado: true,
  permisos: ['pedidos.ver'],
}

async function montarEn(path: string) {
  const router = crearRouter(createMemoryHistory())
  const wrapper = mount(App, {
    global: { plugins: [[PrimeVue, primeVueOptions], router] },
    attachTo: document.body,
  })
  await router.push(path)
  await router.isReady()
  await flushPromises()
  return { router, wrapper }
}

const noAutorizado = () => new ApiError({ tipo: 'no-autorizado', status: 401, mensaje: 'x' })

describe('login (ADM-003)', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    document.body.innerHTML = ''
  })

  it('sin sesión, cualquier pantalla lleva al login recordando a dónde iba', async () => {
    apiMock.mockRejectedValue(noAutorizado())
    const { router } = await montarEn('/pedidos')
    expect(router.currentRoute.value.name).toBe('login')
    expect(router.currentRoute.value.query.desde).toBe('/pedidos')
  })

  it('un login correcto entra a donde iba', async () => {
    apiMock.mockImplementation((ruta) =>
      ruta === '/auth/login' ? Promise.resolve(SESION) : Promise.reject(noAutorizado()),
    )
    const { router, wrapper } = await montarEn('/pedidos')

    await wrapper.get('[data-testid="correo"]').setValue('ana@negocio.mx')
    await wrapper.get('#login-contrasena').setValue('Clave-Segura-2026')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/pedidos'))
  })

  it('con contraseña temporal fuerza la pantalla de cambio', async () => {
    apiMock.mockImplementation((ruta) =>
      ruta === '/auth/login'
        ? Promise.resolve({ ...SESION, debeCambiarContrasena: true })
        : Promise.reject(noAutorizado()),
    )
    const { router, wrapper } = await montarEn('/login')
    await wrapper.get('[data-testid="correo"]').setValue('ana@negocio.mx')
    await wrapper.get('#login-contrasena').setValue('Temporal-2026')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('cambiar-contrasena'))
    await router.push('/pedidos')
    expect(router.currentRoute.value.name).toBe('cambiar-contrasena')
  })

  it('un fallo muestra un mensaje que no revela si el correo existe', async () => {
    apiMock.mockRejectedValue(noAutorizado())
    const { wrapper } = await montarEn('/login')
    await wrapper.get('[data-testid="correo"]').setValue('nadie@negocio.mx')
    await wrapper.get('#login-contrasena').setValue('x')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    const texto = wrapper.get('[data-testid="error-login"]').text()
    expect(texto).toContain('Correo o contraseña incorrectos')
    expect(texto).toContain('15 minutos')
  })

  it('con MFA pide el código de verificación', async () => {
    apiMock.mockRejectedValue(
      new ApiError({
        tipo: 'no-autorizado',
        status: 401,
        mensaje: 'Falta el código',
        code: 'mfa_requerido',
      }),
    )
    const { wrapper } = await montarEn('/login')
    await wrapper.get('[data-testid="correo"]').setValue('ana@negocio.mx')
    await wrapper.get('#login-contrasena').setValue('Clave-Segura-2026')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.find('[data-testid="codigo"]').exists()).toBe(true)
  })
})

describe('regla de contraseña (SEC-003)', () => {
  it.each([
    ['corta1', 'al menos 10'],
    ['1234567890', 'una letra'],
    ['abcdefghij', 'un número'],
  ])('"%s" se rechaza (%s)', (valor, motivo) => {
    expect(reglaContrasena(valor)).toContain(motivo)
  })

  it('una contraseña con letras y números de 10+ caracteres se acepta', () => {
    expect(reglaContrasena('Nueva-Clave-2027')).toBeUndefined()
  })
})
