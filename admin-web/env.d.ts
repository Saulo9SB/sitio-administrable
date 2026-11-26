/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Permisos de desarrollo mientras no hay login: `*` o lista `pedidos.ver,productos.ver`. */
  readonly VITE_DEV_PERMISSIONS?: string
  /** Origen público de las imágenes (R2), p. ej. `https://imagenes.minegocio.mx` (ADM-014, ADM-041). */
  readonly VITE_IMAGENES_ORIGEN?: string
  /** Nombre comercial que muestra el encabezado mientras no hay logo (ADM-041). */
  readonly VITE_NOMBRE_COMERCIAL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
