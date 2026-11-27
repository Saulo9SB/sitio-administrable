/**
 * ADM-034: enlaces para comunicarse con el cliente del pedido. Los teléfonos se guardan a 10 dígitos
 * (México); se marca con +52.
 */
const digitos = (t: string) => t.replace(/\D/g, '')

const internacional = (telefono: string) => {
  const d = digitos(telefono)
  if (d.length === 10) return `52${d}`
  if (d.length === 12 && d.startsWith('52')) return d
  return null
}

export function enlaceLlamar(telefono: string): string | null {
  const n = internacional(telefono)
  return n ? `tel:+${n}` : null
}

export function enlaceWhatsApp(telefono: string, folio: string, nombre: string): string | null {
  const n = internacional(telefono)
  if (!n) return null
  const texto = `Hola ${nombre.split(' ')[0] ?? ''}, te escribimos por tu pedido ${folio}.`.replace(
    /\s+/g,
    ' ',
  )
  return `https://wa.me/${n}?text=${encodeURIComponent(texto)}`
}
