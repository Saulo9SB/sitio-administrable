// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it } from 'vitest'

import ErrorServicio from '../../app/components/ErrorServicio.vue'
import InicioHero from '../../app/components/InicioHero.vue'
import PieDePagina from '../../app/components/PieDePagina.vue'
import { CLAVE_CONTACTO, enlaceWhatsapp, type FooterPagina } from '../../app/utils/pagina'

const ORIGEN = 'https://img.ejemplo.com'

const FOOTER_VACIO: FooterPagina = {
  logo: null, tagline: null, phone: null, email: null, address: null, mapsUrl: null, whatsapp: null,
  businessHours: null, copyrightName: null, hasPrivacyNotice: false, socialLinks: [],
}

describe('Home (PUB-004)', () => {
  it('con hero: imagen a todo el ancho y con prioridad de carga', () => {
    const w = mount(InicioHero, {
      props: { origen: ORIGEN, home: { title: 'Florería Pétalos', objective: 'Flores frescas.', heroImage: { key: 'home/h', alt: 'Ramo', width: 1920, height: 1080 } } },
    })
    const img = w.get('img')
    expect(img.attributes('loading')).toBe('eager')
    expect(img.attributes('sizes')).toBe('100vw')
    expect(w.get('h1').text()).toBe('Florería Pétalos')
  })

  it('sin hero: fondo del color de marca y sin imagen', () => {
    const w = mount(InicioHero, { props: { origen: ORIGEN, home: { title: 'Mi negocio', objective: 'Objetivo.', heroImage: null } } })
    expect(w.get('[data-testid="hero"]').classes()).toContain('hero--sin-imagen')
    expect(w.find('img').exists()).toBe(false)
  })
})

describe('Footer (PUB-009)', () => {
  it('solo muestra los campos con valor, con tel:, mailto: y wa.me', () => {
    const w = mount(PieDePagina, {
      props: {
        nombre: 'Tienda', origen: ORIGEN, anio: 2026,
        footer: {
          ...FOOTER_VACIO, phone: '4771234567', email: 'hola@petalos.mx',
          whatsapp: { number: '524771234567', message: 'Hola, quiero un ramo' }, copyrightName: 'Florería Pétalos',
          socialLinks: [{ network: 'instagram', label: null, url: 'https://instagram.com/petalos' }, { network: 'tiktok', label: null, url: 'https://tiktok.com/@petalos' }],
        },
      },
    })

    const hrefs = w.findAll('a').map((a) => a.attributes('href'))
    expect(hrefs).toContain('tel:+524771234567')
    expect(hrefs).toContain('mailto:hola@petalos.mx')
    expect(hrefs).toContain(enlaceWhatsapp('524771234567', 'Hola, quiero un ramo'))
    expect(w.text()).toContain('477 123 4567')
    expect(w.text()).not.toContain('Cómo llegar')
    expect(w.findAll('[aria-label="Redes sociales"] a').map((a) => a.attributes('aria-label'))).toEqual(['Instagram', 'TikTok'])
    expect(w.get('.pie__copy').text()).toContain('© 2026 Florería Pétalos')
  })

  it('un footer vacío no deja un bloque vacío: solo el copyright', () => {
    const w = mount(PieDePagina, { props: { footer: FOOTER_VACIO, nombre: 'Tienda', origen: ORIGEN, anio: 2026 } })
    expect(w.find('[data-testid="pie-contenido"]').exists()).toBe(false)
    expect(w.text().trim()).toBe('© 2026 Tienda')
  })

  it('sin datos (API caída) también muestra el copyright con el año actual', () => {
    const w = mount(PieDePagina, { props: { footer: null, nombre: 'Tienda', origen: ORIGEN } })
    expect(w.text()).toContain(`© ${new Date().getFullYear()} Tienda`)
  })
})

describe('Error de servicio (PUB-012)', () => {
  beforeEach(() => localStorage.clear())

  it('ofrece reintentar', async () => {
    const w = mount(ErrorServicio)
    await w.get('[data-testid="reintentar"]').trigger('click')
    expect(w.emitted('reintentar')).toHaveLength(1)
    expect(w.text()).toContain('No pudimos cargar la página')
  })

  it('muestra el contacto guardado de una visita anterior', async () => {
    localStorage.setItem(CLAVE_CONTACTO, JSON.stringify({ phone: '4771234567', email: null, whatsapp: '524771234567' }))
    const w = mount(ErrorServicio)
    await flushPromises()
    const contacto = w.get('[data-testid="contacto-cache"]')
    expect(contacto.text()).toContain('477 123 4567')
    expect(contacto.text()).toContain('WhatsApp')
  })

  it('sin contacto guardado no muestra la sección', async () => {
    const w = mount(ErrorServicio)
    await flushPromises()
    expect(w.find('[data-testid="contacto-cache"]').exists()).toBe(false)
  })
})
