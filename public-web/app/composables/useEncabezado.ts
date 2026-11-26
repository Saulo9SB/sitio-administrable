import { categoriasDelMenu, type CategoriaMenu } from '../utils/menu'

export type { CategoriaMenu }

/**
 * PUB-038: categorías marcadas con "Mostrar en el menú", desde /api/categories. Si la ruta falla,
 * la lista queda vacía y el menú muestra solo Inicio y Productos, sin error visible.
 */
export function useMenuCategorias() {
  const { data } = useAsyncData(
    'menu-categorias',
    () => $fetch('/api/categories').then(categoriasDelMenu, () => []),
    { default: () => [] as CategoriaMenu[] },
  )
  return computed(() => data.value ?? [])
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
