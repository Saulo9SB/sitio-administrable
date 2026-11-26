import { beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import PrimeVue from 'primevue/config'
import { createMemoryHistory, createRouter } from 'vue-router'

import AppLayout from '@/components/layout/AppLayout.vue'
import { ApiError } from '@/api/http'
import { primeVueOptions } from '@/plugins/primevue'
import { routes } from '@/router'
import { useIdentidadStore } from '@/stores/identidad'
import { useSessionStore, type Sesion } from '@/stores/session'
import MfaView from '../MfaView.vue'

const apiMock = vi.fn<(...args: unknown[]) => Promise<unknown>>()
vi.mock('@/api/http', async (original) => ({
  ...(await original<typeof import('@/api/http')>()),
  api: (...args: unknown[]) => apiMock(...args),
}))

const SESION: Sesion = {
  id: 'u1',
  nombre: 'Luis',
  correo: 'luis@negocio.mx',
  rol: 'Vendedor',
  esAdministrador: false,
  sucursalId: 's1',
  sucursalNombre: 'Sucursal Centro',
  debeCambiarContrasena: false,
  mfaHabilitado: false,
  permisos: ['pedidos.ver'],
}

function montar(componente: object) {
  const router = createRouter({ history: createMemoryHistory(), routes })
  return mount(componente, { global: { plugins: [[PrimeVue, primeVueOptions], router] } })
}

describe('MFA (ADM-004)', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
  })

  it('muestra el QR y la clave, y un código incorrecto no borra lo escrito', async () => {
    apiMock.mockImplementation((ruta) =>
      ruta === '/auth/mfa/enrolar'
        ? Promise.resolve({
            claveCompartida: 'ABCD EFGH',
            uriOtpauth: 'otpauth://totp/Sitio:luis?secret=ABCDEFGH&issuer=Sitio',
          })
        : Promise.reject(
            new ApiError({
              tipo: 'validacion',
              status: 400,
              mensaje: 'x',
              campos: { codigo: ['El código no es correcto.'] },
            }),
          ),
    )
    const w = montar(MfaView)
    await w.get('[data-testid="activar-mfa"]').trigger('click')
    await flushPromises()

    expect(w.get('[data-testid="qr"]').attributes('src')).toMatch(/^data:image\/svg\+xml/)
    expect(w.get('[data-testid="clave"]').text()).toBe('ABCD EFGH')

    await w.get('[data-testid="codigo"]').setValue('123456')
    await w.get('form').trigger('submit')
    await flushPromises()

    expect(w.get('[data-testid="error-mfa"]').text()).toContain('no es correcto')
    expect((w.get('[data-testid="codigo"]').element as HTMLInputElement).value).toBe('123456')
  })

  it('con un código válido muestra los códigos de recuperación', async () => {
    apiMock.mockImplementation((ruta) =>
      ruta === '/auth/mfa/enrolar'
        ? Promise.resolve({ claveCompartida: 'K', uriOtpauth: 'otpauth://totp/x?secret=K' })
        : Promise.resolve({ habilitado: true, codigosRecuperacion: ['aaa-111', 'bbb-222'] }),
    )
    const w = montar(MfaView)
    await w.get('[data-testid="activar-mfa"]').trigger('click')
    await flushPromises()
    await w.get('[data-testid="codigo"]').setValue('654321')
    await w.get('form').trigger('submit')
    await flushPromises()

    expect(w.get('[data-testid="codigos"]').text()).toContain('aaa-111')
  })

  it('un código con formato inválido se rechaza sin llamar a la API', async () => {
    apiMock.mockResolvedValue({ claveCompartida: 'K', uriOtpauth: 'otpauth://totp/x?secret=K' })
    const w = montar(MfaView)
    await w.get('[data-testid="activar-mfa"]').trigger('click')
    await flushPromises()
    await w.get('[data-testid="codigo"]').setValue('12a')
    await w.get('form').trigger('submit')

    expect(apiMock).toHaveBeenCalledTimes(1)
    expect(w.get('[data-testid="error-mfa"]').text()).toContain('6 dígitos')
  })
})

describe('encabezado con usuario y sucursal (ADM-005)', () => {
  it('muestra el nombre y la sucursal del usuario', () => {
    setActivePinia(createPinia())
    const session = useSessionStore()
    session.usuario = SESION
    const w = montar(AppLayout)
    expect(w.get('[data-testid="usuario-encabezado"]').text()).toContain('Luis · Sucursal Centro')
  })

  it('al Administrador le dice que ve todas las sucursales', () => {
    setActivePinia(createPinia())
    useSessionStore().usuario = {
      ...SESION,
      esAdministrador: true,
      sucursalId: null,
      sucursalNombre: null,
    }
    const w = montar(AppLayout)
    expect(w.get('[data-testid="usuario-encabezado"]').text()).toContain('Todas las sucursales')
  })

  it('sin logo muestra el nombre comercial en texto; con logo, la imagen (ADM-041)', async () => {
    setActivePinia(createPinia())
    const identidad = useIdentidadStore()
    const w = montar(AppLayout)
    expect(w.find('[data-testid="logo-encabezado"]').exists()).toBe(false)
    expect(w.get('[data-testid="marca-negocio"]').text()).toBe(identidad.nombre)

    identidad.desdeTema({ logoClave: 'tema/logo/0193.webp', logoAlt: 'Logo de la tienda' })
    await nextTick()

    const logo = w.get('[data-testid="logo-encabezado"]')
    expect(logo.attributes('src')).toContain('tema/logo/0193.webp')
    expect(logo.attributes('alt')).toBe('Logo de la tienda')
  })
})
