import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import { api, ApiError, configurarHttp, MENSAJE_SIN_CONEXION } from '../http'
import { useErroresFormulario } from '../formulario'

const respuesta = (status: number, cuerpo?: unknown) =>
  new Response(cuerpo === undefined ? null : JSON.stringify(cuerpo), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  })

describe('cliente HTTP (ADM-002)', () => {
  const alNoAutorizado = vi.fn<() => void>()
  const alProhibido = vi.fn<(mensaje: string) => void>()

  beforeEach(() => {
    configurarHttp({ alNoAutorizado, alProhibido })
    document.cookie = 'XSRF-TOKEN=abc%20123'
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    vi.clearAllMocks()
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT'
  })

  it('envía cookies, JSON y el encabezado XSRF en escrituras', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockResolvedValue(respuesta(200, { ok: true }))
    vi.stubGlobal('fetch', fetchMock)

    await expect(api('/marcas', { method: 'POST', body: { nombre: 'Truper' } })).resolves.toEqual({
      ok: true,
    })

    const [url, init] = fetchMock.mock.calls[0]!
    const headers = init?.headers as Record<string, string>
    expect(url).toBe('/api/admin/marcas')
    expect(init?.credentials).toBe('include')
    expect(headers['X-XSRF-TOKEN']).toBe('abc 123')
    expect(init?.body).toBe('{"nombre":"Truper"}')
  })

  it('204 devuelve undefined', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn<typeof fetch>().mockResolvedValue(new Response(null, { status: 204 })),
    )
    await expect(api('/x', { method: 'DELETE' })).resolves.toBeUndefined()
  })

  it('400 trae los errores por campo', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn<typeof fetch>()
        .mockResolvedValue(
          respuesta(400, {
            title: 'Hay datos por corregir.',
            errors: { nombre: ['Es obligatorio.'] },
          }),
        ),
    )

    const error = (await api('/marcas').catch((e) => e)) as ApiError
    expect(error.tipo).toBe('validacion')
    expect(error.campos).toEqual({ nombre: ['Es obligatorio.'] })
  })

  it('401 manda al login', async () => {
    vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockResolvedValue(respuesta(401)))
    await expect(api('/home')).rejects.toMatchObject({ tipo: 'no-autorizado' })
    expect(alNoAutorizado).toHaveBeenCalledOnce()
  })

  it('403 muestra el aviso de permiso', async () => {
    vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockResolvedValue(respuesta(403)))
    await expect(api('/audit')).rejects.toMatchObject({ tipo: 'prohibido' })
    expect(alProhibido).toHaveBeenCalledWith('No tienes permiso para hacer esta acción.')
  })

  it('409 conserva el code y el cuerpo', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn<typeof fetch>()
        .mockResolvedValue(respuesta(409, { code: 'marca_duplicada', detail: 'Ya existe.' })),
    )
    await expect(api('/marcas')).rejects.toMatchObject({
      tipo: 'conflicto',
      code: 'marca_duplicada',
      message: 'Ya existe.',
    })
  })

  it('un error de red dice "Sin conexión con el servidor" y permite reintentar', async () => {
    const fetchMock = vi
      .fn<typeof fetch>()
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValue(respuesta(200, [1]))
    vi.stubGlobal('fetch', fetchMock)

    const error = (await api('/marcas').catch((e) => e)) as ApiError
    expect(error.tipo).toBe('red')
    expect(error.message).toBe(MENSAJE_SIN_CONEXION)
    await expect(error.reintentar!()).resolves.toEqual([1])
  })

  it('useErroresFormulario reparte errores por campo y arma el resumen', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn<typeof fetch>()
        .mockResolvedValue(
          respuesta(400, { errors: { nombre: ['Es obligatorio.'], slug: ['Inválido.'] } }),
        ),
    )
    const form = useErroresFormulario()

    form.capturar(await api('/marcas').catch((e) => e))

    expect(form.de('nombre')).toBe('Es obligatorio.')
    expect(form.resumen.value).toHaveLength(2)
    expect(form.general.value).toBe('')
  })
})
