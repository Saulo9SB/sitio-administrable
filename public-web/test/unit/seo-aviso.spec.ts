import { describe, expect, it } from 'vitest'

import type { Pagina } from '../../app/utils/pagina'
import { jsonLdNegocio, jsonLdSeguro } from '../../app/utils/seo'

const BASE: Pagina = {
  home: { title: 'Florería Pétalos', objective: 'Flores frescas para toda ocasión.', heroImage: { key: 'home/h', alt: 'Ramo' } },
  sections: [],
  footer: {
    logo: null, tagline: null, phone: '4771234567', email: null, address: 'Madero 123, León', mapsUrl: null, whatsapp: null,
    businessHours: null, copyrightName: 'Florería Pétalos S.A.', hasPrivacyNotice: false,
    socialLinks: [{ network: 'instagram', label: null, url: 'https://instagram.com/petalos' }],
  },
  updatedAt: '2026-11-26T00:00:00Z',
}

describe('SEO: JSON-LD LocalBusiness (PUB-011)', () => {
  it('arma el negocio con contacto, imagen del hero y redes', () => {
    const ld = jsonLdNegocio(BASE, 'Tienda', 'https://img.ejemplo.com', 'https://petalos.mx')
    expect(ld).toMatchObject({
      '@context': 'https://schema.org',
      '@type': 'LocalBusiness',
      name: 'Florería Pétalos S.A.',
      telephone: '+524771234567',
      image: 'https://img.ejemplo.com/home/h/1600.webp',
      address: { '@type': 'PostalAddress', streetAddress: 'Madero 123, León', addressCountry: 'MX' },
      sameAs: ['https://instagram.com/petalos'],
    })
  })

  it('omite los campos vacíos', () => {
    const vacio = { ...BASE, home: { ...BASE.home, heroImage: null }, footer: { ...BASE.footer, phone: null, address: null, copyrightName: null, socialLinks: [] } }
    const ld = jsonLdNegocio(vacio, 'Tienda', '', '')
    expect(Object.keys(ld).sort()).toEqual(['@context', '@type', 'description', 'name'])
    expect(ld.name).toBe('Tienda')
  })

  it('el JSON no puede cerrar la etiqueta script', () => {
    expect(jsonLdSeguro({ name: '</script><script>alert(1)</script>' })).not.toContain('</script>')
  })
})
