import { afterEach, describe, expect, it } from 'vitest'
import { mount, type VueWrapper } from '@vue/test-utils'
import PrimeVue from 'primevue/config'
import { nextTick, type Component } from 'vue'
import { generarTema, PALETA_BASE, temaACss } from '@sitio/tema'

import ConfirmarAccion from '../ConfirmarAccion.vue'
import EstadoBadge from '../EstadoBadge.vue'
import EstadoVacio from '../EstadoVacio.vue'
import { ESTADOS, estadoDe, type TipoEstado } from '../estados'
import { primeVueOptions } from '@/plugins/primevue'

describe('diccionario de estados', () => {
  it('pago y entrega tienen exactamente los estados de D-21', () => {
    expect(Object.keys(ESTADOS.pago)).toEqual([
      'pendiente',
      'pagado',
      'vencido',
      'pagado_tras_vencimiento',
      'reembolsado',
    ])
    expect(Object.keys(ESTADOS.entrega)).toEqual([
      'nuevo',
      'en_preparacion',
      'listo_para_recoger',
      'en_camino',
      'entregado',
      'cancelado',
    ])
  })

  it('todo estado tiene texto, icono y tono (nunca solo color)', () => {
    for (const tipo of Object.keys(ESTADOS) as TipoEstado[]) {
      for (const [clave, def] of Object.entries(ESTADOS[tipo])) {
        expect(def.texto.length, `${tipo}.${clave}`).toBeGreaterThan(2)
        expect(def.icono, `${tipo}.${clave}`).toMatch(/^pi-[a-z-]+$/)
      }
    }
  })

  it('solo "Nuevo" y "Pagado tras vencimiento" usan el acento', () => {
    const conAcento = (Object.keys(ESTADOS) as TipoEstado[]).flatMap((t) =>
      Object.entries(ESTADOS[t])
        .filter(([, d]) => d.tono === 'nuevo' || d.tono === 'accion')
        .map(([c]) => `${t}.${c}`),
    )
    expect(conAcento).toEqual(['pago.pagado_tras_vencimiento', 'entrega.nuevo'])
  })

  it('una clave desconocida del servidor se muestra como "Desconocido", sin romper', () => {
    expect(estadoDe('pago', 'otro')).toMatchObject({ texto: 'Desconocido', tono: 'neutral' })
  })
})

describe('EstadoBadge', () => {
  it('muestra texto e icono decorativo con la clase del tono', () => {
    // mount() no infiere el genérico de EstadoBadge (en plantillas sí): se monta sin él.
    const w = mount(EstadoBadge as unknown as Component, {
      props: { tipo: 'pago', estado: 'pagado_tras_vencimiento' },
    })
    expect(w.text()).toBe('Pagado tras vencimiento')
    expect(w.classes()).toContain('estado-badge--accion')
    expect(w.find('i.pi.pi-exclamation-triangle').attributes('aria-hidden')).toBe('true')
  })
})

describe('EstadoVacio', () => {
  it('se anuncia como estado y muestra la acción', () => {
    const w = mount(EstadoVacio, {
      props: { titulo: 'Tu carrito está vacío' },
      slots: { acciones: '<a href="/productos">Ver productos</a>' },
    })
    expect(w.attributes('role')).toBe('status')
    expect(w.text()).toContain('Tu carrito está vacío')
    expect(w.find('a').text()).toBe('Ver productos')
  })
})

// jsdom no implementa ResizeObserver (lo usa el Textarea con auto-resize de PrimeVue).
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
}

describe('ConfirmarAccion', () => {
  let w: VueWrapper | undefined
  afterEach(() => {
    try {
      w?.unmount()
    } finally {
      w = undefined
      document.body.innerHTML = ''
    }
  })

  const montar = (props: Record<string, unknown> = {}) => {
    w = mount(ConfirmarAccion, {
      attachTo: document.body,
      global: { plugins: [[PrimeVue, primeVueOptions]] },
      props: {
        visible: true,
        titulo: '¿Cancelar el pedido F-000231?',
        mensaje: 'Se regresarán 3 productos al inventario.',
        accion: 'Cancelar pedido',
        ...props,
      },
    })
    return w
  }
  const boton = (texto: string) =>
    [...document.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => b.textContent?.trim() === texto,
    )!

  it('dice la consecuencia y el botón para salir se llama "Volver"', async () => {
    montar()
    await nextTick()
    expect(document.body.textContent).toContain('Se regresarán 3 productos al inventario.')
    expect(boton('Volver')).toBeTruthy()
    expect(boton('Cancelar pedido')).toBeTruthy()
  })

  it('sin motivo obligatorio, confirmar emite de inmediato', async () => {
    const c = montar()
    await nextTick()
    boton('Cancelar pedido').click()
    expect(c.emitted('confirmar')).toEqual([[undefined]])
  })

  it('con motivo obligatorio vacío no confirma y muestra el error junto al campo', async () => {
    const c = montar({ motivo: 'Motivo (obligatorio)' })
    await nextTick()
    boton('Cancelar pedido').click()
    await nextTick()
    expect(c.emitted('confirmar')).toBeUndefined()
    const campo = document.querySelector('textarea')!
    const error = document.getElementById(campo.getAttribute('aria-describedby')!)
    expect(error?.textContent).toContain('Escribe el motivo')
    expect(campo.getAttribute('aria-invalid')).toBe('true')
  })

  it('con motivo válido emite el motivo sin espacios sobrantes', async () => {
    const c = montar({ motivo: 'Motivo (obligatorio)' })
    await nextTick()
    const campo = document.querySelector('textarea')!
    campo.value = '  El cliente ya no lo necesita  '
    campo.dispatchEvent(new Event('input'))
    boton('Cancelar pedido').click()
    expect(c.emitted('confirmar')).toEqual([['El cliente ya no lo necesita']])
  })

  it('"Volver" cierra sin confirmar', async () => {
    const c = montar()
    await nextTick()
    boton('Volver').click()
    expect(c.emitted('update:visible')).toEqual([[false]])
    expect(c.emitted('confirmar')).toBeUndefined()
  })
})

describe('tema-base.css (INF-019)', () => {
  // src/assets/tema-base.css lo escribe esta prueba con el generador compartido.
  // Para regenerarlo: `npm test -- -u`. En CI falla si no coincide con @sitio/tema.
  it('son los colores de la paleta Base generados por @sitio/tema (oscuro en .app-dark)', async () => {
    const css =
      '/* Colores de marca de la paleta Base, generados por @sitio/tema. No editar a mano:\n' +
      ' * se regenera con `npm test -- -u`. El tema del negocio lo aplica ADM-040. */\n' +
      temaACss(generarTema(PALETA_BASE), '.app-dark')
    await expect(css).toMatchFileSnapshot('../../../assets/tema-base.css')
  })
})
