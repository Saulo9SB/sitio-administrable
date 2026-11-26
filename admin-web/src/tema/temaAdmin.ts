import { updatePreset } from '@primeuix/themes'
import { generarTema, temaACss, type ColoresTema, type Escala, type Tema } from '@sitio/tema'

import { api } from '@/api/http'

/** Respuesta de `GET /api/admin/tema` (API-068). */
export interface TemaApi {
  paleta: {
    id: string
    clave: string
    nombre: string
    colorMarca: string
    colorAcento: string
    esPredefinida: boolean
  }
  colorMarca: string
  colorAcento: string
  personalizado: boolean
  logoClave: string | null
  logoAlt: string | null
  modificado: { updatedAt: string; updatedBy: string }
}

export interface PaletaApi {
  id: string
  clave: string
  nombre: string
  colorMarca: string
  colorAcento: string
  esPredefinida: boolean
}

export const ID_ESTILO_TEMA = 'tema-negocio'

/** Escala 50–950 de la marca en el formato de `semantic.primary` de PrimeVue. */
export function presetPrimario(escala: Escala): Record<string, string> {
  return Object.fromEntries(Object.entries(escala).map(([paso, color]) => [paso, color]))
}

/**
 * ADM-040: aplica el tema al admin sin recargar. PrimeVue toma la escala de la marca
 * (`updatePreset`, claro y oscuro desde la misma escala) y los tokens propios
 * (`--primary`, `--accent`…) van en una hoja `<style>` con su versión `.app-dark`.
 */
export function aplicarTema(
  colores: ColoresTema,
  actualizar: (preset: { semantic: { primary: Record<string, string> } }) => unknown = updatePreset,
): Tema {
  const tema = generarTema(colores)
  actualizar({ semantic: { primary: presetPrimario(tema.escalas.marca) } })

  let estilo = document.getElementById(ID_ESTILO_TEMA) as HTMLStyleElement | null
  if (!estilo) {
    estilo = document.createElement('style')
    estilo.id = ID_ESTILO_TEMA
    document.head.appendChild(estilo)
  }
  estilo.textContent = temaACss(tema, '.app-dark')
  return tema
}

/**
 * Al iniciar la app: lee el tema del negocio y lo aplica. Si la API falla, el admin se queda
 * con la paleta base (tema-base.css) y sigue funcionando; nunca bloquea el arranque.
 */
export async function cargarTemaInicial(
  leer = () => api<TemaApi>('/tema'),
): Promise<TemaApi | undefined> {
  try {
    const tema = await leer()
    aplicarTema({ marca: tema.colorMarca, acento: tema.colorAcento })
    return tema
  } catch (error) {
    console.warn('No se pudo cargar el tema del negocio; se usa la paleta base.', error)
    return undefined
  }
}
