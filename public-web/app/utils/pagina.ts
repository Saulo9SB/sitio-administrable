/** Contrato de `GET /api/page` (vista v_public_page, DB-007). */
export interface ImagenPagina {
  key: string
  alt: string
  caption?: string | null
  width?: number
  height?: number
}

export interface RedSocial {
  network: string
  label: string | null
  url: string
}

export interface FooterPagina {
  logo: ImagenPagina | null
  tagline: string | null
  phone: string | null
  email: string | null
  address: string | null
  mapsUrl: string | null
  whatsapp: { number: string; message: string | null } | null
  businessHours: string | null
  copyrightName: string | null
  hasPrivacyNotice: boolean
  socialLinks: RedSocial[]
}

export const LAYOUTS_SECCION = ['grid', 'carousel', 'alternating'] as const
export type LayoutSeccion = (typeof LAYOUTS_SECCION)[number]

export interface SeccionPagina {
  id: string
  title: string | null
  description: string | null
  layout: string
  images: ImagenPagina[]
}

export interface Pagina {
  home: { title: string; objective: string; heroImage: ImagenPagina | null }
  sections: SeccionPagina[]
  footer: FooterPagina
  updatedAt: string
}

/** Layout de la sección; un valor desconocido (versión futura de la BD) cae en `grid`. */
export function layoutSeccion(layout: string): LayoutSeccion {
  return (LAYOUTS_SECCION as readonly string[]).includes(layout) ? (layout as LayoutSeccion) : 'grid'
}

/** Id del `<h2>` de la sección, para `aria-labelledby`. */
export const tituloSeccionId = (id: string) => `seccion-${id}-titulo`

/** Teléfono de 10 dígitos para mostrar: "477 123 4567". */
export function formatearTelefono(telefono: string): string {
  return /^\d{10}$/.test(telefono) ? `${telefono.slice(0, 3)} ${telefono.slice(3, 6)} ${telefono.slice(6)}` : telefono
}

export const enlaceTelefono = (telefono: string) => `tel:+52${telefono}`

export const enlaceCorreo = (correo: string) => `mailto:${correo}`

/** wa.me con el mensaje prellenado (si lo hay). */
export function enlaceWhatsapp(numero: string, mensaje?: string | null): string {
  return `https://wa.me/${numero}${mensaje ? `?text=${encodeURIComponent(mensaje)}` : ''}`
}

/** ¿El footer tiene algo que mostrar además del copyright? */
export function footerConContenido(f: FooterPagina | null | undefined): boolean {
  if (!f) return false
  return Boolean(
    f.logo || f.tagline || f.phone || f.email || f.address || f.mapsUrl || f.whatsapp || f.businessHours ||
      f.hasPrivacyNotice || f.socialLinks.length > 0,
  )
}

/** Datos de contacto que se guardan en el navegador para mostrarlos si la API falla (PUB-012). */
export interface ContactoGuardado {
  phone: string | null
  email: string | null
  whatsapp: string | null
}

export const CLAVE_CONTACTO = 'sitio-contacto'

export function contactoDe(f: FooterPagina): ContactoGuardado {
  return { phone: f.phone, email: f.email, whatsapp: f.whatsapp?.number ?? null }
}
