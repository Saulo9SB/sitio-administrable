/** PUB-038: categorías del menú público. */
export interface CategoriaMenu {
  nombre: string
  slug: string
}

interface CategoriaApi extends CategoriaMenu {
  orden: number
  mostrarEnMenu: boolean
}

/** Cuántas caben en la barra de escritorio antes de agrupar el resto en "Más". */
export const MAXIMO_VISIBLES = 8

/** Solo las marcadas "Mostrar en el menú", en su orden. Una respuesta inesperada da lista vacía. */
export function categoriasDelMenu(lista: unknown): CategoriaMenu[] {
  if (!Array.isArray(lista)) return []
  return (lista as CategoriaApi[])
    .filter((c) => c && c.mostrarEnMenu && typeof c.slug === 'string' && typeof c.nombre === 'string')
    .sort((a, b) => a.orden - b.orden || a.nombre.localeCompare(b.nombre, 'es'))
    .map(({ nombre, slug }) => ({ nombre, slug }))
}

export function dividirMenu(lista: CategoriaMenu[], maximo = MAXIMO_VISIBLES) {
  // Si solo sobraría una, cabe en lugar del botón "Más".
  if (lista.length <= maximo + 1) return { visibles: lista, mas: [] as CategoriaMenu[] }
  return { visibles: lista.slice(0, maximo), mas: lista.slice(maximo) }
}
