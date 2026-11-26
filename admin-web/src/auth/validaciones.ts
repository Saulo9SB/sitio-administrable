/** Validaciones en vivo del admin; la API vuelve a validar siempre. */

export type TipoPersona = 'fisica' | 'moral'

/** RFC (doc 04 §2): formato del SAT y longitud según el tipo de persona (12 moral, 13 física). */
export function errorRfc(rfc: string, tipo: TipoPersona | ''): string | undefined {
  const valor = rfc.trim().toUpperCase()
  if (!valor) return 'Es obligatorio.'
  if (!/^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$/.test(valor)) return 'El RFC no tiene un formato válido.'
  if (tipo === 'moral' && valor.length !== 12)
    return 'Una persona moral tiene RFC de 12 caracteres.'
  if (tipo === 'fisica' && valor.length !== 13)
    return 'Una persona física tiene RFC de 13 caracteres.'
  return undefined
}

/** CLABE de 18 dígitos con dígito de control (pesos 3, 7, 1), igual que la API (API-047). */
export function clabeValida(clabe: string): boolean {
  const d = clabe.replace(/\D/g, '')
  if (d.length !== 18) return false
  const pesos = [3, 7, 1]
  let suma = 0
  for (let i = 0; i < 17; i++) suma += (Number(d[i]) * pesos[i % 3]!) % 10
  return (10 - (suma % 10)) % 10 === Number(d[17])
}
