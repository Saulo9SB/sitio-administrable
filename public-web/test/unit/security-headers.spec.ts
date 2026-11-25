import { describe, expect, it } from 'vitest'

import {
  addNonceToScripts,
  buildCsp,
  createNonce,
  normalizeOrigin,
  STATIC_SECURITY_HEADERS,
} from '../../security/headers'

const directive = (csp: string, name: string) =>
  csp.split('; ').find((d) => d === name || d.startsWith(`${name} `))

describe('buildCsp', () => {
  const csp = buildCsp({ nonce: 'abc123==', imagesOrigin: 'https://img.ejemplo.mx/ruta?x=1' })

  it('los scripts solo se permiten con nonce, sin unsafe-inline ni unsafe-eval', () => {
    const scripts = directive(csp, 'script-src')!
    expect(scripts).toContain("'nonce-abc123=='")
    expect(scripts).toContain("'strict-dynamic'")
    expect(scripts).not.toContain('unsafe-inline')
    expect(scripts).not.toContain('unsafe-eval')
  })

  it('permite Turnstile y Mercado Pago', () => {
    expect(directive(csp, 'script-src')).toContain('https://challenges.cloudflare.com')
    expect(directive(csp, 'frame-src')).toContain('https://challenges.cloudflare.com')
    expect(directive(csp, 'frame-src')).toContain('https://*.mercadopago.com')
  })

  it('permite imágenes del origen de R2 (solo el origen, sin ruta)', () => {
    expect(directive(csp, 'img-src')).toContain('https://img.ejemplo.mx')
    expect(directive(csp, 'img-src')).not.toContain('/ruta')
  })

  it('bloquea marcos, plugins y cambios de base', () => {
    expect(directive(csp, 'frame-ancestors')).toBe("frame-ancestors 'none'")
    expect(directive(csp, 'object-src')).toBe("object-src 'none'")
    expect(directive(csp, 'base-uri')).toBe("base-uri 'self'")
    expect(directive(csp, 'upgrade-insecure-requests')).toBe('upgrade-insecure-requests')
  })

  it('sin origen de R2 no agrega nada extra a img-src', () => {
    expect(directive(buildCsp({ nonce: 'x' }), 'img-src')).not.toContain('img.')
  })

  it('rechaza un nonce que podría inyectar directivas', () => {
    expect(() => buildCsp({ nonce: "x'; script-src *" })).toThrow()
  })
})

describe('normalizeOrigin', () => {
  it.each([
    ['https://img.ejemplo.mx', 'https://img.ejemplo.mx'],
    ['https://img.ejemplo.mx/a/b', 'https://img.ejemplo.mx'],
    ['http://img.ejemplo.mx', undefined],
    ['javascript:alert(1)', undefined],
    ['no es url', undefined],
    ['', undefined],
  ])('%s → %s', (input, expected) => expect(normalizeOrigin(input)).toBe(expected))
})

describe('addNonceToScripts', () => {
  it('agrega nonce a scripts sin nonce y respeta los que ya tienen', () => {
    const html = '<script>a()</script><script type="module" src="/x.js"></script><script nonce="otro">b()</script>'

    const out = addNonceToScripts(html, 'N1')

    expect(out).toBe(
      '<script nonce="N1">a()</script><script nonce="N1" type="module" src="/x.js"></script><script nonce="otro">b()</script>',
    )
  })

  it('no toca etiquetas que solo empiezan parecido', () => {
    expect(addNonceToScripts('<scripts></scripts>', 'N1')).toBe('<scripts></scripts>')
  })
})

describe('createNonce', () => {
  it('es base64 de 16 bytes y distinto cada vez', () => {
    const a = createNonce()
    expect(a).toMatch(/^[A-Za-z0-9+/]{22}==$/)
    expect(createNonce()).not.toBe(a)
  })
})

describe('STATIC_SECURITY_HEADERS', () => {
  it('incluye HSTS de un año, nosniff y DENY', () => {
    expect(STATIC_SECURITY_HEADERS['Strict-Transport-Security']).toMatch(/^max-age=31536000/)
    expect(STATIC_SECURITY_HEADERS['X-Content-Type-Options']).toBe('nosniff')
    expect(STATIC_SECURITY_HEADERS['X-Frame-Options']).toBe('DENY')
  })
})
