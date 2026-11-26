import { ref } from 'vue'
import { defineStore } from 'pinia'

import type { TemaApi } from '@/tema/temaAdmin'

export interface LogoNegocio {
  clave: string
  alt: string
}

/**
 * ADM-041: identidad del negocio para el encabezado del admin. Con logo se muestra la imagen;
 * sin logo, el nombre comercial en texto. Se llena al arrancar (`GET /tema`) y al subir un logo
 * en la pantalla Identidad, así el encabezado cambia sin recargar.
 */
export const useIdentidadStore = defineStore('identidad', () => {
  const nombre = ref(import.meta.env.VITE_NOMBRE_COMERCIAL || 'Administración del sitio')
  const logo = ref<LogoNegocio | null>(null)

  function fijarLogo(nuevo: LogoNegocio | null) {
    logo.value = nuevo
  }

  function desdeTema(tema: Pick<TemaApi, 'logoClave' | 'logoAlt'>) {
    fijarLogo(tema.logoClave ? { clave: tema.logoClave, alt: tema.logoAlt ?? '' } : null)
  }

  return { nombre, logo, fijarLogo, desdeTema }
})
