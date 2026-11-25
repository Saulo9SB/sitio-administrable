/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Permisos de desarrollo mientras no hay login: `*` o lista `pedidos.ver,productos.ver`. */
  readonly VITE_DEV_PERMISSIONS?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
