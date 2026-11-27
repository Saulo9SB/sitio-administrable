/**
 * ADM-029: códigos postales de una zona de entrega. Se capturan uno por renglón (o separados por
 * coma): "37000" cubre todo el CP y "37000 Centro" solo esa colonia. Lo inválido se reporta por
 * renglón para mostrarlo junto al campo.
 */
export interface CpZona {
  cp: string
  colonia: string | null
}

export interface LecturaCps {
  cps: CpZona[]
  errores: string[]
}

export function leerCps(texto: string): LecturaCps {
  const cps: CpZona[] = []
  const errores: string[] = []
  const vistos = new Set<string>()
  const renglones = texto
    .split(/[\n,;]+/)
    .map((r) => r.trim())
    .filter(Boolean)
  for (const r of renglones) {
    const m = /^(\S+)\s*(.*)$/.exec(r)!
    const cp = m[1]!
    const colonia = m[2]!.trim() || null
    if (!/^\d{5}$/.test(cp)) {
      errores.push(`«${cp}» no es un código postal de 5 dígitos.`)
      continue
    }
    const clave = `${cp}|${(colonia ?? '').toLowerCase()}`
    if (vistos.has(clave)) continue
    vistos.add(clave)
    cps.push({ cp, colonia })
  }
  if (!renglones.length) errores.push('Agrega al menos un código postal.')
  return { cps, errores }
}

export const cpsATexto = (cps: CpZona[]) =>
  cps.map((c) => (c.colonia ? `${c.cp} ${c.colonia}` : c.cp)).join('\n')
