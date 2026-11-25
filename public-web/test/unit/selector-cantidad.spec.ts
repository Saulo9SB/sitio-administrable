// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import SelectorCantidad from '../../app/components/SelectorCantidad.vue'
import type { ReglaUnidad } from '../../app/utils/cantidad'

const METRO: ReglaUnidad = { minimo: 0.5, incremento: 0.5, decimales: 1, unidad: 'm' }
const PIEZA: ReglaUnidad = { minimo: 1, incremento: 1, decimales: 0, unidad: 'pza' }

/** Monta y conecta v-model para que el componente vea sus propios cambios. */
function conModelo(regla: ReglaUnidad, valor: number, disponible = 120) {
  const w = mount(SelectorCantidad, { props: { regla, disponible, etiqueta: 'Cantidad', modelValue: valor } })
  w.vm.$watch(
    () => w.emitted('update:modelValue')?.at(-1)?.[0],
    (v) => v !== undefined && w.setProps({ modelValue: v as number }),
  )
  return w
}

const boton = (w: ReturnType<typeof mount>, nombre: string) => w.find(`button[aria-label="${nombre}"]`)
const ultimo = (w: ReturnType<typeof mount>) => w.emitted('update:modelValue')?.at(-1)?.[0]

describe('SelectorCantidad (PUB-021)', () => {
  it('es un grupo con etiqueta visible; los botones dicen cuánto suman o quitan', () => {
    const w = conModelo(METRO, 1)
    const grupo = w.find('[role="group"]')
    const etiqueta = w.find(`#${grupo.attributes('aria-labelledby')}`)
    expect(etiqueta.text()).toBe('Cantidad')
    expect(boton(w, 'Quitar 0.5 m').exists()).toBe(true)
    expect(boton(w, 'Agregar 0.5 m').exists()).toBe(true)
    expect(w.find('input').attributes('inputmode')).toBe('decimal')
    expect(w.text()).toContain('Desde 0.5 m, de 0.5 en 0.5.')
  })

  it('una unidad entera usa teclado numérico y no muestra ayuda de incremento', () => {
    const w = conModelo(PIEZA, 1)
    expect(w.find('input').attributes('inputmode')).toBe('numeric')
    expect(w.text()).not.toContain('Desde')
  })

  it('+ y − avanzan por el incremento; − se deshabilita en el mínimo', async () => {
    const w = conModelo(METRO, 0.5)
    expect(boton(w, 'Quitar 0.5 m').attributes('disabled')).toBeDefined()
    await boton(w, 'Agregar 0.5 m').trigger('click')
    expect(ultimo(w)).toBe(1)
    expect(w.find('input').element.value).toBe('1.0')
    expect(boton(w, 'Quitar 0.5 m').attributes('disabled')).toBeUndefined()
  })

  it('+ se deshabilita al llegar al disponible', () => {
    const w = conModelo(METRO, 12.5, 12.7)
    expect(boton(w, 'Agregar 0.5 m').attributes('disabled')).toBeDefined()
  })

  it("'1.25' en piezas se corrige a 1 y lo anuncia en una región aria-live", async () => {
    const w = conModelo(PIEZA, 3)
    const campo = w.find('input')
    await campo.setValue('1.25')
    await campo.trigger('change')
    expect(ultimo(w)).toBe(1)
    expect(campo.element.value).toBe('1')
    const mensaje = w.find('[data-testid="mensaje-cantidad"]')
    expect(mensaje.attributes('aria-live')).toBe('polite')
    expect(mensaje.text()).toBe('Ajustamos a 1 pza: se vende en cantidades enteras.')
    expect(campo.attributes('aria-describedby')).toContain(mensaje.attributes('id'))
  })

  it('acepta coma decimal y Enter confirma', async () => {
    const w = conModelo(METRO, 1)
    const campo = w.find('input')
    await campo.setValue('2,5')
    await campo.trigger('keydown', { key: 'Enter' })
    expect(ultimo(w)).toBe(2.5)
    expect(w.find('[data-testid="mensaje-cantidad"]').text()).toBe('')
  })

  it('texto que no es número conserva la cantidad anterior y explica qué escribir', async () => {
    const w = conModelo(METRO, 1.5)
    const campo = w.find('input')
    await campo.setValue('mucho')
    await campo.trigger('change')
    expect(campo.element.value).toBe('1.5')
    expect(w.find('[data-testid="mensaje-cantidad"]').text()).toBe('Escribe una cantidad, por ejemplo 0.5.')
  })

  it('sin existencias para el mínimo, todo queda deshabilitado', () => {
    const w = conModelo(METRO, 0.5, 0.3)
    expect(w.find('input').attributes('disabled')).toBeDefined()
    expect(boton(w, 'Agregar 0.5 m').attributes('disabled')).toBeDefined()
  })
})
