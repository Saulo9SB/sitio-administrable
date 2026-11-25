/**
 * Reglas de cantidad por unidad de medida (RN-C05, D-40): mínimo, incremento y decimales.
 * El servidor vuelve a validar todo al crear el pedido; esto es para que el cliente nunca
 * envíe una cantidad que será rechazada. Se trabaja con enteros escalados (10^decimales)
 * para no arrastrar errores de punto flotante (0.1 + 0.2).
 */

export interface ReglaUnidad {
  /** Cantidad mínima por línea, p. ej. 0.5 (m). */
  minimo: number
  /** Incremento válido desde el mínimo, p. ej. 0.5. */
  incremento: number
  /** Decimales que acepta la unidad (0 = solo enteros, máximo 3). */
  decimales: number
  /** Abreviatura para mostrar: "pza", "m", "kg". */
  unidad: string
}

/** Tope por línea aunque haya más existencias (evita errores de captura como 10000). */
export const MAXIMO_POR_LINEA = 999

export type MotivoAjuste = 'decimales' | 'incremento' | 'minimo' | 'maximo'

export interface ResultadoCantidad {
  /** Cantidad válida, o `null` si no hay nada que vender (disponible menor al mínimo). */
  valor: number | null
  motivo: MotivoAjuste | null
  /** Mensaje para el cliente cuando se corrigió la cantidad. */
  mensaje: string | null
}

const escala = (r: ReglaUnidad) => 10 ** r.decimales
const aEntero = (v: number, f: number) => Math.round(v * f)

/** Formatea una cantidad con los decimales de su unidad: 1.5 → "1.5", 2 (kg, 3 dec) → "2.000". */
export function formatearCantidad(valor: number, regla: ReglaUnidad): string {
  return valor.toFixed(regla.decimales)
}

/** Lee lo que escribió el cliente; acepta coma o punto decimal. `null` si no es un número ≥ 0. */
export function parsearCantidad(texto: string): number | null {
  const limpio = texto.trim().replace(',', '.')
  if (!/^(\d+(\.\d*)?|\.\d+)$/.test(limpio)) return null
  return Number(limpio)
}

/** Máximo válido: el disponible (y nunca más de 999), bajado al último múltiplo del incremento. */
export function maximoValido(regla: ReglaUnidad, disponible: number): number | null {
  const f = escala(regla)
  const min = aEntero(regla.minimo, f)
  const inc = aEntero(regla.incremento, f)
  const tope = aEntero(Math.min(disponible, MAXIMO_POR_LINEA), f)
  if (tope < min) return null
  return (min + Math.floor((tope - min) / inc) * inc) / f
}

/** Corrige una cantidad a la más cercana que cumple la regla y el disponible, y dice por qué. */
export function normalizarCantidad(valor: number, regla: ReglaUnidad, disponible: number): ResultadoCantidad {
  const f = escala(regla)
  const u = regla.unidad
  const fmt = (v: number) => formatearCantidad(v, regla)
  const max = maximoValido(regla, disponible)
  if (max === null) return { valor: null, motivo: null, mensaje: null }

  const min = aEntero(regla.minimo, f)
  const inc = aEntero(regla.incremento, f)
  const exacto = valor * f
  let v = Math.round(exacto)
  let motivo: MotivoAjuste | null = Math.abs(exacto - v) > 1e-9 ? 'decimales' : null

  const multiplo = min + Math.round((v - min) / inc) * inc
  if (multiplo !== v && !motivo) motivo = 'incremento'
  v = multiplo

  const maxEntero = aEntero(max, f)
  if (v < min) {
    v = min
    motivo = 'minimo'
  } else if (v > maxEntero) {
    v = maxEntero
    motivo = 'maximo'
  }

  const final = v / f
  const mensajes: Record<MotivoAjuste, string> = {
    decimales:
      regla.decimales === 0
        ? `Ajustamos a ${fmt(final)} ${u}: se vende en cantidades enteras.`
        : `Ajustamos a ${fmt(final)} ${u}: se aceptan hasta ${regla.decimales} decimales.`,
    incremento: `Ajustamos a ${fmt(final)} ${u}: se vende de ${fmt(regla.incremento)} en ${fmt(regla.incremento)} ${u}.`,
    minimo: `La cantidad mínima es ${fmt(regla.minimo)} ${u}.`,
    maximo:
      disponible < MAXIMO_POR_LINEA
        ? `Solo hay ${fmt(max)} ${u} disponibles.`
        : `La cantidad máxima por producto es ${fmt(max)} ${u}.`,
  }
  return { valor: final, motivo, mensaje: motivo ? mensajes[motivo] : null }
}

/** Suma (+1) o resta (−1) un incremento, sin salir del mínimo ni del máximo válido. */
export function pasoCantidad(valor: number, direccion: 1 | -1, regla: ReglaUnidad, disponible: number): number | null {
  return normalizarCantidad(valor + direccion * regla.incremento, regla, disponible).valor
}
