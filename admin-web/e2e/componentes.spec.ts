import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

// ADM-006: componentes comunes en el catálogo de desarrollo (/componentes).

/** Espera a que terminen las animaciones (el diálogo entra escalado y con fundido). */
const sinAnimaciones = (page: import('@playwright/test').Page) =>
  page.waitForFunction(() => document.getAnimations().every((a) => a.playState !== 'running'))

test.beforeEach(async ({ page }) => {
  await page.goto('/componentes')
  await expect(page.getByRole('heading', { level: 1, name: 'Componentes comunes' })).toBeVisible()
})

test('sin problemas de accesibilidad (axe, WCAG 2.2 AA), también con el diálogo abierto', async ({ page }) => {
  const revisar = async () =>
    (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze()).violations.map(
      (v) => `${v.id} (${v.nodes.length})`,
    )
  expect(await revisar()).toEqual([])
  await page.getByRole('button', { name: 'Cancelar pedido' }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await sinAnimaciones(page)
  expect(await revisar()).toEqual([])
})

test('cada badge muestra su texto (no solo color)', async ({ page }) => {
  const entrega = page.getByTestId('estados-entrega')
  for (const texto of ['Nuevo', 'En preparación', 'Listo para recoger', 'En camino', 'Entregado', 'Cancelado']) {
    await expect(entrega.getByText(texto, { exact: true })).toBeVisible()
  }
})

test('Escape cierra la confirmación sin confirmar', async ({ page }) => {
  await page.getByRole('button', { name: 'Eliminar sección' }).click()
  const dialogo = page.getByRole('dialog', { name: /Eliminar la sección/ })
  await expect(dialogo).toBeVisible()
  await expect(dialogo.getByRole('button', { name: 'Volver' })).toBeFocused()
  await page.keyboard.press('Escape')
  await expect(dialogo).toBeHidden()
  await expect(page.getByTestId('ultima-confirmacion')).toHaveCount(0)
})

test('con motivo obligatorio: sin motivo avisa junto al campo; con motivo confirma (solo teclado)', async ({ page }) => {
  await page.getByRole('button', { name: 'Cancelar pedido' }).click()
  const dialogo = page.getByRole('dialog', { name: /Cancelar el pedido/ })
  const motivo = dialogo.getByRole('textbox', { name: 'Motivo (obligatorio)' })
  await expect(motivo).toBeFocused()

  await dialogo.getByTestId('confirmar-accion-boton').click()
  await expect(motivo).toHaveAttribute('aria-invalid', 'true')
  await expect(dialogo.getByRole('alert')).toContainText('Escribe el motivo')
  await expect(dialogo).toBeVisible()

  await motivo.fill('El cliente ya no lo necesita')
  await page.keyboard.press('Tab') // → Volver
  await page.keyboard.press('Tab') // → Cancelar pedido
  await expect(dialogo.getByTestId('confirmar-accion-boton')).toBeFocused()
  await page.keyboard.press('Enter')
  await expect(page.getByTestId('ultima-confirmacion')).toHaveText('Confirmado — Cancelar pedido: El cliente ya no lo necesita')
})

test('los botones del diálogo miden al menos 44 px de alto', async ({ page }) => {
  await page.getByRole('button', { name: 'Eliminar sección' }).click()
  const dialogo = page.getByRole('dialog')
  await sinAnimaciones(page)
  for (const nombre of ['Volver', 'Eliminar sección']) {
    // offsetHeight: alto real del layout, sin la escala de la animación.
    const alto = await dialogo.getByRole('button', { name: nombre }).evaluate((b) => (b as HTMLElement).offsetHeight)
    expect(alto, nombre).toBeGreaterThanOrEqual(44)
  }
})
