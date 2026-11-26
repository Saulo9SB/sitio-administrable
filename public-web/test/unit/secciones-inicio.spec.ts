// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'

import SeccionInicio from '../../app/components/SeccionInicio.vue'
import { layoutSeccion, type SeccionPagina } from '../../app/utils/pagina'

const ORIGEN = 'https://img.ejemplo.com'

const seccion = (extra: Partial<SeccionPagina> = {}): SeccionPagina => ({
  id: '7',
  title: 'Nuestros arreglos',
  description: 'Hechos a mano cada mañana.',
  layout: 'grid',
  images: [
    { key: 'sec/a', alt: 'Ramo de rosas', caption: 'Rosas rojas', width: 1200, height: 900 },
    { key: 'sec/b', alt: 'Centro de mesa', caption: null, width: 1200, height: 900 },
  ],
  ...extra,
})

describe('Secciones del Home', () => {
  it('pinta título, descripción, imágenes en lazy y leyendas solo si hay', () => {
    const w = mount(SeccionInicio, { props: { seccion: seccion(), origen: ORIGEN } })
    const s = w.get('[data-testid="seccion"]')
    expect(s.classes()).toContain('seccion--grid')
    expect(s.attributes('aria-labelledby')).toBe('seccion-7-titulo')
    expect(w.get('h2').attributes('id')).toBe('seccion-7-titulo')
    expect(w.get('h2').text()).toBe('Nuestros arreglos')
    expect(w.text()).toContain('Hechos a mano cada mañana.')

    const imgs = w.findAll('img')
    expect(imgs).toHaveLength(2)
    expect(imgs.every((i) => i.attributes('loading') === 'lazy')).toBe(true)
    expect(imgs[0]!.attributes('alt')).toBe('Ramo de rosas')
    expect(w.findAll('figcaption').map((f) => f.text())).toEqual(['Rosas rojas'])
  })

  it('cada imagen abre el lightbox con su leyenda', async () => {
    const w = mount(SeccionInicio, { props: { seccion: seccion(), origen: ORIGEN }, attachTo: document.body })
    expect(w.find('[data-testid="lightbox"]').exists()).toBe(false)

    const botones = w.findAll('button.seccion__abrir')
    expect(botones[0]!.attributes('aria-label')).toBe('Ver imagen ampliada: Rosas rojas')
    expect(botones[1]!.attributes('aria-label')).toBe('Ver imagen ampliada: Centro de mesa')

    await botones[0]!.trigger('click')
    const lb = w.get('[data-testid="lightbox"]')
    expect(lb.attributes('aria-label')).toBe('Rosas rojas')
    expect(lb.get('figcaption').text()).toBe('Rosas rojas')

    await lb.get('.lightbox__cerrar').trigger('click')
    expect(w.find('[data-testid="lightbox"]').exists()).toBe(false)
    w.unmount()
  })

  it('carousel: flechas solo con más de una imagen', () => {
    const con = mount(SeccionInicio, { props: { seccion: seccion({ layout: 'carousel' }), origen: ORIGEN } })
    expect(con.get('[data-testid="seccion"]').classes()).toContain('seccion--carousel')
    expect(con.find('[data-testid="anterior"]').exists()).toBe(true)
    expect(con.find('[data-testid="siguiente"]').exists()).toBe(true)
    expect(con.get('ul').attributes('tabindex')).toBe('0')

    const una = mount(SeccionInicio, { props: { seccion: seccion({ layout: 'carousel', images: seccion().images.slice(0, 1) }), origen: ORIGEN } })
    expect(una.find('[data-testid="siguiente"]').exists()).toBe(false)
  })

  it('alternating usa su clase de layout', () => {
    const w = mount(SeccionInicio, { props: { seccion: seccion({ layout: 'alternating' }), origen: ORIGEN } })
    expect(w.get('[data-testid="seccion"]').classes()).toContain('seccion--alternating')
  })

  it('sin título: se nombra como galería; sin nada: no se pinta', () => {
    const sinTitulo = mount(SeccionInicio, { props: { seccion: seccion({ title: null }), origen: ORIGEN } })
    expect(sinTitulo.find('h2').exists()).toBe(false)
    expect(sinTitulo.get('[data-testid="seccion"]').attributes('aria-label')).toBe('Galería')

    const vacia = mount(SeccionInicio, { props: { seccion: seccion({ title: null, description: null, images: [] }), origen: ORIGEN } })
    expect(vacia.find('[data-testid="seccion"]').exists()).toBe(false)
  })

  it('un layout desconocido cae en grid', () => {
    expect(layoutSeccion('carousel')).toBe('carousel')
    expect(layoutSeccion('mosaico')).toBe('grid')
  })
})
