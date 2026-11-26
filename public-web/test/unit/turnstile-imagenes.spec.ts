// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'

import ImagenLightbox from '../../app/components/ImagenLightbox.vue'
import ImagenResponsiva from '../../app/components/ImagenResponsiva.vue'
import { srcsetImagen, urlImagen } from '../../app/utils/imagenes'
import { URL_SITEVERIFY, verificarTurnstile } from '../../server/utils/turnstile'

const respuestaCf = (cuerpo: unknown, status = 200) =>
  new Response(JSON.stringify(cuerpo), { status, headers: { 'Content-Type': 'application/json' } })

describe('verificarTurnstile (INT-006)', () => {
  it('un token válido pasa y se envía secreto, token e IP', async () => {
    const fetchFn = vi.fn<typeof fetch>().mockResolvedValue(respuestaCf({ success: true }))

    await expect(verificarTurnstile('tok', '203.0.113.7', { secreto: 's3cr3t', fetchFn })).resolves.toBe(true)

    const [url, init] = fetchFn.mock.calls[0]!
    const cuerpo = init?.body as URLSearchParams
    expect(url).toBe(URL_SITEVERIFY)
    expect(cuerpo.get('secret')).toBe('s3cr3t')
    expect(cuerpo.get('response')).toBe('tok')
    expect(cuerpo.get('remoteip')).toBe('203.0.113.7')
  })

  it.each(['', '   ', null, undefined])('un token vacío (%s) es false sin llamar a Cloudflare', async (token) => {
    const fetchFn = vi.fn<typeof fetch>()
    await expect(verificarTurnstile(token, null, { secreto: 's', fetchFn })).resolves.toBe(false)
    expect(fetchFn).not.toHaveBeenCalled()
  })

  it('un token reutilizado (Cloudflare responde success=false) es false', async () => {
    const fetchFn = vi.fn<typeof fetch>().mockResolvedValue(respuestaCf({ success: false, 'error-codes': ['timeout-or-duplicate'] }))
    await expect(verificarTurnstile('usado', null, { secreto: 's', fetchFn })).resolves.toBe(false)
  })

  it('si Cloudflare no responde, no se verifica', async () => {
    const fetchFn = vi.fn<typeof fetch>().mockRejectedValue(new TypeError('sin red'))
    await expect(verificarTurnstile('tok', null, { secreto: 's', fetchFn })).resolves.toBe(false)
  })

  it('sin secreto configurado nunca pasa', async () => {
    await expect(verificarTurnstile('tok', null, { secreto: '', fetchFn: vi.fn<typeof fetch>() })).resolves.toBe(false)
  })
})

describe('imágenes responsivas (PUB-005)', () => {
  const ORIGEN = 'https://img.ejemplo.com/'

  it('arma las URL de las variantes sin dobles barras', () => {
    expect(urlImagen(ORIGEN, '/home/ab12/', 800)).toBe('https://img.ejemplo.com/home/ab12/800.webp')
    expect(srcsetImagen(ORIGEN, 'home/ab12')).toBe(
      'https://img.ejemplo.com/home/ab12/400.webp 400w, https://img.ejemplo.com/home/ab12/800.webp 800w, https://img.ejemplo.com/home/ab12/1600.webp 1600w',
    )
  })

  it('es lazy por defecto y con dimensiones', () => {
    const img = mount(ImagenResponsiva, { props: { clave: 'p/1', alt: 'Ramo', origen: ORIGEN, ancho: 800, alto: 600 } }).get('img')
    expect(img.attributes('loading')).toBe('lazy')
    expect(img.attributes('width')).toBe('800')
    expect(img.attributes('sizes')).toBe('100vw')
  })

  it('el hero no es lazy y tiene prioridad alta', () => {
    const img = mount(ImagenResponsiva, { props: { clave: 'home/h', alt: 'Hero', origen: ORIGEN, prioridad: true } }).get('img')
    expect(img.attributes('loading')).toBe('eager')
    expect(img.attributes('fetchpriority')).toBe('high')
  })

  it('una imagen que no carga muestra un recuadro con el texto alternativo', async () => {
    const w = mount(ImagenResponsiva, { props: { clave: 'p/rota', alt: 'Martillo', origen: ORIGEN } })
    await w.get('img').trigger('error')
    expect(w.get('[data-testid="imagen-fallo"]').attributes('aria-label')).toBe('Martillo')
    expect(w.find('img').exists()).toBe(false)
  })

  it('el lightbox se nombra con la leyenda y la muestra en figcaption', async () => {
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
      this.setAttribute('open', '')
    }
    const w = mount(ImagenLightbox, {
      props: { clave: 'p/1', alt: 'Ramo de rosas', origen: ORIGEN, leyenda: 'Ramo de 12 rosas rojas', abierto: false },
      attachTo: document.body,
    })
    await w.setProps({ abierto: true })
    await nextTick()

    const dialogo = w.get('[data-testid="lightbox"]')
    expect(dialogo.attributes('aria-label')).toBe('Ramo de 12 rosas rojas')
    expect(dialogo.get('figcaption').text()).toBe('Ramo de 12 rosas rojas')
    expect(dialogo.element.hasAttribute('open')).toBe(true)
    w.unmount()
  })
})
