import { expect, test } from '@playwright/test'

// SEC-013: encabezados de seguridad y CSP sin bloquear recursos legítimos.

test('la página carga, hidrata y no registra violaciones de CSP', async ({ page }) => {
  const violaciones: string[] = []
  page.on('console', (msg) => {
    if (/content security policy|refused to (load|execute|connect|frame)/i.test(msg.text())) {
      violaciones.push(msg.text())
    }
  })
  await page.exposeFunction('reportarViolacion', (detalle: string) => violaciones.push(detalle))
  await page.addInitScript(() => {
    document.addEventListener('securitypolicyviolation', (e) => {
      // @ts-expect-error función expuesta por Playwright
      window.reportarViolacion(`${e.violatedDirective} → ${e.blockedURI}`)
    })
  })

  const response = await page.goto('/')
  // El layout se pinta con o sin BD (sin ella el Home muestra el error amable, PUB-012).
  await expect(page.locator('main#contenido')).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  // Nuxt ya hidrató: la app de Vue está montada en el cliente.
  await expect.poll(() => page.evaluate(() => Boolean(document.querySelector('#__nuxt')?.__vue_app__))).toBe(true)

  expect(response?.headers()['content-security-policy']).toContain("'strict-dynamic'")
  expect(violaciones).toEqual([])
})

test('cada respuesta HTML trae un nonce nuevo y todos sus scripts lo usan', async ({ request }) => {
  const nonceDe = (csp: string | undefined) => /'nonce-([^']+)'/.exec(csp ?? '')?.[1]

  const primera = await request.get('/')
  const segunda = await request.get('/')
  const nonce = nonceDe(primera.headers()['content-security-policy'])
  const html = await primera.text()

  expect(nonce).toBeTruthy()
  expect(nonce).not.toBe(nonceDe(segunda.headers()['content-security-policy']))
  const scripts = html.match(/<script\b[^>]*>/g) ?? []
  expect(scripts.length).toBeGreaterThan(0)
  for (const script of scripts) expect(script).toContain(`nonce="${nonce}"`)
})

test('las páginas y la API traen los encabezados de seguridad', async ({ request }) => {
  for (const path of ['/', '/api/health']) {
    const headers = (await request.get(path)).headers()
    expect(headers['strict-transport-security'], path).toMatch(/^max-age=31536000/)
    expect(headers['x-content-type-options'], path).toBe('nosniff')
    expect(headers['x-frame-options'], path).toBe('DENY')
    expect(headers['referrer-policy'], path).toBe('strict-origin-when-cross-origin')
    expect(headers['permissions-policy'], path).toContain('camera=()')
  }
})

test('a 360 px no hay scroll horizontal', async ({ page }) => {
  await page.goto('/')
  const { scroll, cliente } = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    cliente: document.documentElement.clientWidth,
  }))
  expect(scroll).toBeLessThanOrEqual(cliente)
})
