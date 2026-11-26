/**
 * Cliente HTTP del admin (ADM-002). Envuelve `fetch` con:
 * - cookies de sesión (`credentials: 'include'`) y el encabezado XSRF leído de la cookie;
 * - JSON de ida y vuelta;
 * - errores tipados a partir del ProblemDetails de la API (API-001): 400 con errores por campo,
 *   401 → al login, 403 → aviso, 409 con `code`, y error de red con reintento.
 */

export const API_BASE = '/api/admin'
export const COOKIE_XSRF = 'XSRF-TOKEN'
export const HEADER_XSRF = 'X-XSRF-TOKEN'
export const MENSAJE_SIN_CONEXION = 'Sin conexión con el servidor'

export type TipoError =
  'validacion' | 'no-autorizado' | 'prohibido' | 'no-encontrado' | 'conflicto' | 'servidor' | 'red'

export class ApiError extends Error {
  readonly tipo: TipoError
  readonly status: number
  /** Código estable de la API (`marca_duplicada`…) cuando lo hay. */
  readonly code?: string
  /** Errores por campo (400): `{ nombre: ['Es obligatorio.'] }`. */
  readonly campos: Record<string, string[]>
  /** El cuerpo completo, por si trae datos extra (p. ej. `sucursales` en un 409). */
  readonly cuerpo?: Record<string, unknown>
  /** Repite la misma petición (para el botón "Reintentar"). */
  readonly reintentar?: () => Promise<unknown>

  constructor(opciones: {
    tipo: TipoError
    status: number
    mensaje: string
    code?: string
    campos?: Record<string, string[]>
    cuerpo?: Record<string, unknown>
    reintentar?: () => Promise<unknown>
  }) {
    super(opciones.mensaje)
    this.name = 'ApiError'
    this.tipo = opciones.tipo
    this.status = opciones.status
    this.code = opciones.code
    this.campos = opciones.campos ?? {}
    this.cuerpo = opciones.cuerpo
    this.reintentar = opciones.reintentar
  }
}

export interface ManejadoresHttp {
  /** 401: la sesión no existe o venció. Por defecto, ir al login. */
  alNoAutorizado: () => void
  /** 403: el usuario no tiene permiso para esa acción. */
  alProhibido: (mensaje: string) => void
  /** 403 mfa_obligatorio (SEC-006): el Administrador debe activar la verificación en dos pasos. */
  alMfaObligatorio: () => void
}

const manejadores: ManejadoresHttp = {
  alNoAutorizado: () => {
    const desde = encodeURIComponent(window.location.pathname + window.location.search)
    window.location.assign(`/login?desde=${desde}`)
  },
  alProhibido: () => {},
  alMfaObligatorio: () => {},
}

/** Cambia qué pasa ante 401/403 (main.ts conecta el aviso; las pruebas, espías). */
export function configurarHttp(nuevos: Partial<ManejadoresHttp>) {
  Object.assign(manejadores, nuevos)
}

function leerCookie(nombre: string): string | undefined {
  return document.cookie
    .split('; ')
    .find((c) => c.startsWith(`${nombre}=`))
    ?.slice(nombre.length + 1)
}

const TIPO_POR_STATUS: Record<number, TipoError> = {
  400: 'validacion',
  401: 'no-autorizado',
  403: 'prohibido',
  404: 'no-encontrado',
  409: 'conflicto',
}

export interface OpcionesPeticion {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  /** Se envía como JSON; un `FormData` se envía tal cual (multipart). */
  body?: unknown
  signal?: AbortSignal
}

/** Petición a la API de admin. Devuelve el JSON (o `undefined` en 204) o lanza {@link ApiError}. */
export async function api<T>(ruta: string, opciones: OpcionesPeticion = {}): Promise<T> {
  const { method = 'GET', body, signal } = opciones
  const headers: Record<string, string> = { Accept: 'application/json' }
  const esForm = typeof FormData !== 'undefined' && body instanceof FormData
  if (body !== undefined && !esForm) headers['Content-Type'] = 'application/json'
  const xsrf = leerCookie(COOKIE_XSRF)
  if (xsrf && method !== 'GET') headers[HEADER_XSRF] = decodeURIComponent(xsrf)

  const reintentar = () => api<T>(ruta, opciones)
  let respuesta: Response
  try {
    respuesta = await fetch(`${API_BASE}${ruta}`, {
      method,
      headers,
      credentials: 'include',
      signal,
      body: body === undefined ? undefined : esForm ? (body as FormData) : JSON.stringify(body),
    })
  } catch (e) {
    if (e instanceof DOMException && e.name === 'AbortError') throw e
    throw new ApiError({ tipo: 'red', status: 0, mensaje: MENSAJE_SIN_CONEXION, reintentar })
  }

  if (respuesta.ok) {
    if (respuesta.status === 204) return undefined as T
    const texto = await respuesta.text()
    return (texto ? JSON.parse(texto) : undefined) as T
  }

  const cuerpo = await leerProblema(respuesta)
  const tipo = TIPO_POR_STATUS[respuesta.status] ?? 'servidor'
  const mensaje =
    (cuerpo.detail as string | undefined) ??
    (cuerpo.title as string | undefined) ??
    'Ocurrió un error inesperado.'
  const error = new ApiError({
    tipo,
    status: respuesta.status,
    mensaje,
    code: cuerpo.code as string | undefined,
    campos: (cuerpo.errors as Record<string, string[]> | undefined) ?? {},
    cuerpo,
    reintentar: tipo === 'servidor' ? reintentar : undefined,
  })

  // El login fallido también es 401, pero ahí no hay que redirigir a ningún lado.
  if (tipo === 'no-autorizado' && !ruta.startsWith('/auth/')) manejadores.alNoAutorizado()
  if (tipo === 'prohibido' && error.code === 'mfa_obligatorio') manejadores.alMfaObligatorio()
  else if (tipo === 'prohibido')
    manejadores.alProhibido('No tienes permiso para hacer esta acción.')
  throw error
}

async function leerProblema(respuesta: Response): Promise<Record<string, unknown>> {
  try {
    const texto = await respuesta.text()
    return texto ? (JSON.parse(texto) as Record<string, unknown>) : {}
  } catch {
    return {}
  }
}
