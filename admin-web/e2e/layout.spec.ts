import { expect, test, type Page } from '@playwright/test'

// El servidor de pruebas arranca con VITE_DEV_PERMISSIONS=pedidos.ver,productos.ver.

async function sinScrollHorizontal(page: Page) {
  const { scroll, cliente } = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    cliente: document.documentElement.clientWidth,
  }))
  expect(scroll, 'la página no debe desplazarse horizontalmente').toBeLessThanOrEqual(cliente)
}

test('la página de inicio no tiene scroll horizontal', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Panel de administración' })).toBeVisible()
  await sinScrollHorizontal(page)
})

test('el menú solo muestra opciones permitidas y navega', async ({ page, isMobile }, testInfo) => {
  await page.goto('/')
  if (testInfo.project.name === 'movil-360' || isMobile) {
    await page.getByTestId('abrir-menu').click()
  }
  const menu = page.getByRole('navigation', { name: 'Menú principal' }).last()

  await expect(menu.getByRole('link', { name: 'Pedidos' })).toBeVisible()
  await expect(menu.getByRole('link', { name: 'Usuarios y roles' })).toHaveCount(0)
  await expect(menu.getByRole('link', { name: 'Página de inicio' })).toHaveCount(0)

  await menu.getByRole('link', { name: 'Pedidos' }).click()
  await expect(page).toHaveURL(/\/pedidos$/)
  await expect(page.getByRole('heading', { name: 'Pedidos' })).toBeVisible()
  await sinScrollHorizontal(page)
})

test('entrar por URL a una pantalla sin permiso redirige a 403', async ({ page }) => {
  await page.goto('/usuarios')

  await expect(page).toHaveURL(/\/403\?desde=(%2F|\/)usuarios$/)
  await expect(
    page.getByRole('heading', { name: 'No tienes permiso para ver esta pantalla' }),
  ).toBeVisible()
  await sinScrollHorizontal(page)
})

test('a 360 px el menú lateral se oculta y se abre con el botón', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'movil-360', 'solo aplica en móvil')
  await page.goto('/')

  await expect(page.locator('.layout__lateral')).toBeHidden()
  await page.getByRole('button', { name: 'Abrir menú' }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await page.getByRole('dialog').getByRole('link', { name: 'Productos' }).click()
  await expect(page.getByRole('dialog')).toBeHidden()
  await expect(page).toHaveURL(/\/productos$/)
})

test('el menú se recorre con teclado', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'escritorio', 'en escritorio el menú está siempre visible')
  await page.goto('/')

  await page.keyboard.press('Tab') // "Saltar al contenido"
  await expect(page.getByRole('link', { name: 'Saltar al contenido' })).toBeFocused()
  await page.keyboard.press('Tab') // Inicio
  await page.keyboard.press('Tab') // Pedidos
  await expect(page.getByRole('link', { name: 'Pedidos' })).toBeFocused()
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\/pedidos$/)
})
