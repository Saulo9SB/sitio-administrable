/**
 * Bloquea en el build los módulos de Node que no funcionan en Cloudflare (Workers/Pages).
 *
 * Por defecto Nitro sustituye esos módulos por "mocks" de unenv: el build pasa,
 * pero la ruta falla en producción. Con este plugin el build falla en cuanto
 * código propio (no de node_modules) importa uno de ellos.
 */
import type { Plugin } from 'rollup'

/** Módulos sin soporte (o con soporte que no debe usarse) en el runtime de Cloudflare. */
export const FORBIDDEN_NODE_MODULES = [
  'child_process',
  'cluster',
  'dgram',
  'fs',
  'fs/promises',
  'inspector',
  'readline',
  'repl',
  'v8',
  'vm',
  'worker_threads',
] as const

/** ¿Es `id` (con o sin prefijo `node:`) un módulo prohibido? */
export function isForbiddenNodeImport(id: string): boolean {
  const name = id.startsWith('node:') ? id.slice('node:'.length) : id
  return (FORBIDDEN_NODE_MODULES as readonly string[]).includes(name)
}

const normalize = (path: string) => path.replace(/\\/g, '/').toLowerCase()

/**
 * ¿El archivo que importa es código propio? Debe ser un archivo real dentro de `rootDir`
 * y fuera de node_modules. Los módulos virtuales de Nitro (p. ej. su runtime de desarrollo,
 * que sí usa worker_threads) no cuentan.
 */
export function isProjectFile(importer: string | undefined, rootDir: string): boolean {
  if (importer === undefined || importer.startsWith('\0')) return false
  const file = normalize(importer)
  const root = normalize(rootDir).replace(/\/?$/, '/')
  return file.startsWith(root) && !file.includes('/node_modules/')
}

export function forbidNodeModules(rootDir: string): Plugin {
  return {
    name: 'sitio:forbid-node-modules',
    resolveId(id, importer) {
      if (isForbiddenNodeImport(id) && isProjectFile(importer, rootDir)) {
        this.error(
          `"${id}" no está disponible en Cloudflare y no puede usarse en el código del servidor ` +
            `(importado desde ${importer}). Usa una API web (fetch, crypto.subtle, R2) en su lugar.`,
        )
      }
      return null
    },
  }
}
