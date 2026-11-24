/** Ruta mínima de servidor: confirma que el SSR y /server/api responden en Cloudflare. */
export default defineEventHandler(() => ({ status: 'ok' as const }))
