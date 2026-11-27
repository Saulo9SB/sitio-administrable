import { beforeEach, describe, expect, it } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory } from 'vue-router'

import App from '@/App.vue'
import { Permisos } from '@/auth/permissions'
import { primeVueOptions } from '@/plugins/primevue'
import { crearRouter } from '@/router'
import { useSessionStore } from '@/stores/session'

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

describe('navegación por permisos', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    useSessionStore().setPermisos([Permisos.pedidosVer])
  })

  it('una ruta permitida se abre', async () => {
    const { router, wrapper } = await montarEn('/pedidos')

    expect(router.currentRoute.value.name).toBe('pedidos')
    wrapper.unmount()
  })

  it('una ruta sin permiso redirige a /403 y recuerda el destino', async () => {
    const { router, wrapper } = await montarEn('/usuarios')

    expect(router.currentRoute.value.name).toBe('forbidden')
    expect(router.currentRoute.value.query.desde).toBe('/usuarios')
    expect(wrapper.find('[data-testid="forbidden"]').exists()).toBe(true)
    wrapper.unmount()
  })

  it('el menú solo muestra las opciones permitidas', async () => {
    const { wrapper } = await montarEn('/')

    expect(wrapper.find('[data-testid="nav-pedidos"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="nav-usuarios"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="nav-productos"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('una ruta inexistente muestra la página 404', async () => {
    const { router, wrapper } = await montarEn('/no-existe')

    expect(router.currentRoute.value.name).toBe('not-found')
    expect(wrapper.find('[data-testid="not-found"]').exists()).toBe(true)
    wrapper.unmount()
  })
})
