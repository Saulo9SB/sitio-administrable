import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

// PUB-003: encabezado con menú, buscador y carrito; menú ☰ en móvil; accesible con teclado.

const esMovil = (nombre: string) => nombre === 'movil-360'

test('sin problemas de accesibilidad (axe, WCAG 2.2 AA) en Inicio, Productos y Carrito', async ({ page }) => {
  for (const ruta of ['/', '/productos', '/carrito']) {
    await page.goto(ruta)
    const { violations } = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()
    expect(violations.map((v) => `${ruta}: ${v.id} (${v.nodes.length})`)).toEqual([])
  }
})

test('el encabezado lleva al inicio, a productos y al carrito', async ({ page }, info) => {
  await page.goto('/')
  if (esMovil(info.project.name)) await page.getByTestId('abrir-menu').click()
  const nav = page.getByRole('navigation', { name: esMovil(info.project.name) ? 'Menú' : 'Principal' })
  await nav.getByRole('link', { name: 'Productos' }).click()
  await expect(page).toHaveURL(/\/productos$/)
  await expect(page.getByRole('heading', { level: 1, name: 'Productos' })).toBeVisible()

  await page.getByRole('link', { name: /^Carrito, 0 productos$/ }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Carrito' })).toBeVisible()
  await expect(page.getByTestId('contador-carrito')).toHaveCount(0)
})

test('el buscador envía a /productos con la búsqueda en la URL', async ({ page }) => {
  await page.goto('/')
  const buscar = page.getByRole('searchbox', { name: 'Buscar productos' })
  await buscar.fill('rosas rojas')
  await buscar.press('Enter')
  await expect(page).toHaveURL(/\/productos\?q=rosas\+rojas$/)
  await expect(page.getByRole('searchbox', { name: 'Buscar productos' })).toHaveValue('rosas rojas')
})

test('"Saltar al contenido" es lo primero del teclado y lleva al contenido', async ({ page }) => {
  await page.goto('/')
  await page.keyboard.press('Tab')
  const saltar = page.getByRole('link', { name: 'Saltar al contenido' })
  await expect(saltar).toBeFocused()
  await expect(saltar).toBeInViewport()
  await page.keyboard.press('Enter')
  await expect(page.locator('#contenido')).toBeFocused()
})

test('sin categorías configuradas no se muestra la barra de categorías', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByTestId('menu-categorias')).toHaveCount(0)
})

test('sin scroll horizontal en ninguna página', async ({ page }) => {
  for (const ruta of ['/', '/productos', '/carrito']) {
    await page.goto(ruta)
    const { scroll, cliente } = await page.evaluate(() => ({
      scroll: document.documentElement.scrollWidth,
      cliente: document.documentElement.clientWidth,
    }))
    expect(scroll, ruta).toBeLessThanOrEqual(cliente)
  }
})

test.describe('móvil', () => {
  test.beforeEach(({ page: _page }, info) => test.skip(!esMovil(info.project.name), 'solo en 360 px'))

  test('el menú ☰ abre con el foco en el primer enlace y Escape lo cierra devolviendo el foco', async ({ page }) => {
    await page.goto('/')
    const boton = page.getByTestId('abrir-menu')
    await expect(boton).toHaveAttribute('aria-expanded', 'false')
    await expect(page.getByTestId('menu-movil')).toBeHidden()

    await boton.click()
    await expect(boton).toHaveAttribute('aria-expanded', 'true')
    await expect(boton).toHaveAccessibleName('Cerrar menú')
    await expect(page.getByTestId('menu-movil').getByRole('link', { name: 'Inicio' })).toBeFocused()

    await page.keyboard.press('Escape')
    await expect(page.getByTestId('menu-movil')).toBeHidden()
    await expect(boton).toBeFocused()
  })

  test('los controles del encabezado miden al menos 44×44 px', async ({ page }) => {
    await page.goto('/')
    for (const nombre of ['Abrir menú', 'Buscar']) {
      const caja = await page.getByRole('button', { name: nombre }).boundingBox()
      expect(caja!.width, nombre).toBeGreaterThanOrEqual(44)
      expect(caja!.height, nombre).toBeGreaterThanOrEqual(44)
    }
    const carrito = await page.getByRole('link', { name: /^Carrito/ }).boundingBox()
    expect(carrito!.width).toBeGreaterThanOrEqual(44)
    expect(carrito!.height).toBeGreaterThanOrEqual(44)
  })
})

test.describe('escritorio', () => {
  test.beforeEach(({ page: _page }, info) => test.skip(esMovil(info.project.name), 'solo en escritorio'))

  test('sin botón ☰ y con la navegación principal visible; la página actual se marca', async ({ page }) => {
    await page.goto('/productos')
    await expect(page.getByTestId('abrir-menu')).toBeHidden()
    const actual = page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Productos' })
    await expect(actual).toHaveAttribute('aria-current', 'page')
  })
})
