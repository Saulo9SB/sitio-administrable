import { CLAVE_CONTACTO, contactoDe, type Pagina } from '../utils/pagina'

/**
 * Datos de la página (PUB-002): una sola petición compartida por el Home y el footer (misma clave).
 * Cuando llegan bien, el contacto se guarda en el navegador para mostrarlo si después la API falla
 * (PUB-012).
 */
export function usePagina() {
  const resultado = useFetch<Pagina>('/api/page', { key: 'pagina' })

  if (import.meta.client) {
    watch(
      resultado.data,
      (pagina) => {
        if (!pagina) return
        try {
          localStorage.setItem(CLAVE_CONTACTO, JSON.stringify(contactoDe(pagina.footer)))
        } catch {
          /* almacenamiento bloqueado: no es crítico */
        }
      },
      { immediate: true },
    )
  }

  return resultado
}
