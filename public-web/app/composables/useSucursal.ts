import {
  guardarSucursal,
  leerSucursalGuardada,
  resolverSucursal,
  type SucursalOpcion,
} from '../utils/sucursal'

/**
 * PUB-016: sucursal activa del cliente. Se resuelve en el navegador (localStorage); en el servidor
 * queda pendiente. `pedir` indica que hay que mostrar el selector antes del catálogo.
 */
export function useSucursal() {
  const sucursales = useState<SucursalOpcion[]>('sucursales', () => [])
  const actual = useState<SucursalOpcion | null>('sucursal-actual', () => null)
  const pedir = useState<boolean>('sucursal-pedir', () => false)
  const lista = useState<boolean>('sucursal-lista', () => false)

  async function cargar() {
    if (lista.value) return
    try {
      sucursales.value = await $fetch<SucursalOpcion[]>('/api/branches')
    } catch {
      sucursales.value = []
    }
    const r = resolverSucursal(sucursales.value, leerSucursalGuardada())
    actual.value = r.sucursal
    pedir.value = r.pedir
    if (!r.sucursal) guardarSucursal(null)
    lista.value = true
  }

  function elegir(id: string) {
    const s = sucursales.value.find((x) => x.id === id)
    if (!s) return
    actual.value = s
    pedir.value = false
    guardarSucursal(id)
  }

  function cambiar() {
    pedir.value = sucursales.value.length > 1
  }

  return { sucursales, actual, pedir, lista, cargar, elegir, cambiar }
}
