import {
  agregar,
  cambiarCantidad,
  guardarCarrito,
  leerCarrito,
  paraSucursal,
  productosEnCarrito,
  quitar,
  subtotal,
  vaciar,
  type Carrito,
  type LineaCarrito,
} from '../utils/carrito'

/**
 * PUB-022: estado del carrito. Se lee de localStorage al cargar en el navegador
 * (`plugins/carrito.client.ts`) y se guarda en cada cambio; si no hay almacenamiento, vive en
 * memoria sin romper la página. Mantiene al día el contador del encabezado.
 */
export function useCarrito() {
  const carrito = useState<Carrito>('carrito', () => ({ sucursalId: null, lineas: [] }))
  const aviso = useState<string>('carrito-aviso', () => '')
  const contador = useCarritoCantidad()

  function fijar(c: Carrito) {
    carrito.value = c
    contador.value = productosEnCarrito(c)
    guardarCarrito(c)
  }

  return {
    carrito,
    aviso,
    subtotal: computed(() => subtotal(carrito.value)),
    cargar: () => {
      const c = leerCarrito()
      carrito.value = c
      contador.value = productosEnCarrito(c)
    },
    agregar: (linea: LineaCarrito) => fijar(agregar(carrito.value, linea)),
    cambiar: (slug: string, cantidad: number) => fijar(cambiarCantidad(carrito.value, slug, cantidad)),
    quitar: (slug: string) => fijar(quitar(carrito.value, slug)),
    vaciar: () => fijar(vaciar(carrito.value)),
    reemplazar: (c: Carrito) => fijar(c),
    usarSucursal: (id: string | null) => {
      const r = paraSucursal(carrito.value, id)
      if (r.vaciado) aviso.value = 'Cambiaste de sucursal: vaciamos tu carrito porque las existencias son distintas.'
      if (r.carrito !== carrito.value) fijar(r.carrito)
    },
  }
}
