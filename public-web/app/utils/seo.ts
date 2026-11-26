import { urlImagen } from './imagenes'
import type { Pagina } from './pagina'

/**
 * PUB-011: JSON-LD `LocalBusiness` a partir del Home y el footer. Solo incluye los campos con
 * valor (un campo vacío se omite, no se manda como "" ni null).
 */
export function jsonLdNegocio(pagina: Pagina, nombre: string, origenImagenes: string, urlSitio: string): Record<string, unknown> {
  const f = pagina.footer
  const datos: Record<string, unknown> = {
    '@context': 'https://schema.org',
    '@type': 'LocalBusiness',
    name: f.copyrightName || nombre,
    description: pagina.home.objective || undefined,
    url: urlSitio || undefined,
    image: pagina.home.heroImage && origenImagenes ? urlImagen(origenImagenes, pagina.home.heroImage.key, 1600) : undefined,
    telephone: f.phone ? `+52${f.phone}` : undefined,
    email: f.email || undefined,
    address: f.address ? { '@type': 'PostalAddress', streetAddress: f.address, addressCountry: 'MX' } : undefined,
    hasMap: f.mapsUrl || undefined,
    openingHours: f.businessHours || undefined,
    sameAs: f.socialLinks.length > 0 ? f.socialLinks.map((r) => r.url) : undefined,
  }
  return Object.fromEntries(Object.entries(datos).filter(([, v]) => v !== undefined))
}

/** JSON para un `<script type="application/ld+json">`: escapa `<` para que el texto no cierre la etiqueta. */
export function jsonLdSeguro(datos: Record<string, unknown>): string {
  return JSON.stringify(datos).replace(/</g, '\\u003c')
}
