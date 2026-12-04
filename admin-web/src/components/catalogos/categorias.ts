/** ADM-020: contrato de categorías (API-021) y de "aplicar SAT a productos" (API-031). */
export interface Categoria {
  id: string
  nombre: string
  slug: string
  orden: number
  activa: boolean
  mostrarEnMenu: boolean
  claveProdServSugerida: string | null
  unidadMedidaSugeridaId: string | null
  objetoImpuestoSugerido: string | null
  tasaIvaSugerida: number | null
  modificado: { updatedAt: string; updatedBy: string }
}

/** Datos SAT que se pueden aplicar a los productos; en la tasa, `null` = exento. */
export interface DatosSat {
  claveProdServ: string | null
  objetoImpuesto: string | null
  tasaIva: number | null
}

/** Nombres de campo que acepta la API (`CamposSat`). */
export const CAMPOS_SAT = ['claveProdServ', 'objetoImpuesto', 'tasaIva'] as const
export type CampoSat = (typeof CAMPOS_SAT)[number]

export interface AplicarSatResultado {
  aplicado: boolean
  productos: Partial<Record<CampoSat, number>>
  total: number
}

const ETIQUETA_CAMPO: Record<CampoSat, string> = {
  claveProdServ: 'clave de producto o servicio',
  objetoImpuesto: 'objeto de impuesto',
  tasaIva: 'tasa de IVA',
}

/** Campos cuyo valor cambió en la categoría: son los únicos que tiene sentido aplicar. */
export function camposSatCambiados(antes: DatosSat, despues: DatosSat): CampoSat[] {
  return CAMPOS_SAT.filter((c) => antes[c] !== despues[c])
}

/** Una línea por campo con productos por cambiar: "3 productos: clave de producto o servicio". */
export function resumenAplicarSat(r: AplicarSatResultado): string[] {
  return CAMPOS_SAT.flatMap((c) => {
    const n = r.productos[c] ?? 0
    return n > 0 ? [`${ETIQUETA_CAMPO[c]}: ${n} ${n === 1 ? 'producto' : 'productos'}`] : []
  })
}
