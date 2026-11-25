/** Categoría que aparece en el menú público (D-53). La llena PUB-038 desde /api/categories. */
export interface CategoriaMenu {
  nombre: string
  slug: string
}

/**
 * Categorías marcadas con "Mostrar en el menú". Mientras no exista la ruta pública
 * (PUB-013/PUB-038) queda vacía y el menú muestra solo Inicio y Productos.
 */
export function useMenuCategorias() {
  return useState<CategoriaMenu[]>('menu-categorias', () => [])
}

/** Unidades en el carrito, para el contador del encabezado. La llena el carrito (PUB-022). */
export function useCarritoCantidad() {
  return useState<number>('carrito-cantidad', () => 0)
}

/**
 * Identidad del negocio para el encabezado. El logo vendrá del tema configurado en el admin
 * (ADM-041); mientras tanto se muestra el nombre comercial en texto.
 */
export function useIdentidad() {
  const config = useRuntimeConfig()
  return {
    nombre: config.public.nombreComercial || 'Tienda',
    logo: null as { url: string; alt: string } | null,
  }
}
