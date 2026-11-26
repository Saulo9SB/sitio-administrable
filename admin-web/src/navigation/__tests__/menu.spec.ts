import { describe, expect, it } from 'vitest'

import { Permisos, parseDevPermissions, TODOS_LOS_PERMISOS, type Permiso } from '@/auth/permissions'
import { MENU, menuVisible } from '@/navigation/menu'

const con =
  (...permisos: Permiso[]) =>
  (p: Permiso | undefined) =>
    p === undefined || permisos.includes(p)

const etiquetas = (secciones: ReturnType<typeof menuVisible>) =>
  secciones.flatMap((s) => s.items.map((i) => i.etiqueta))

describe('menuVisible', () => {
  it('sin permisos solo muestra Inicio y la seguridad de su cuenta, y oculta secciones vacías', () => {
    const menu = menuVisible(con())

    expect(etiquetas(menu)).toEqual(['Inicio', 'Seguridad de mi cuenta'])
    expect(menu.map((s) => s.titulo)).toEqual(['General', 'Mi cuenta'])
  })

  it('un vendedor (pedidos, productos y clientes) no ve contenido, inventario ni usuarios', () => {
    const menu = menuVisible(con(Permisos.pedidosVer, Permisos.productosVer, Permisos.clientesVer))

    expect(etiquetas(menu)).toEqual([
      'Inicio',
      'Pedidos',
      'Productos',
      'Categorías',
      'Marcas',
      'Unidades de medida',
      'Clientes',
      'Seguridad de mi cuenta',
    ])
    expect(menu.map((s) => s.titulo)).not.toContain('Administración')
  })

  it('con todos los permisos muestra el menú completo', () => {
    const total = MENU.reduce((n, s) => n + s.items.length, 0)

    expect(etiquetas(menuVisible(con(...TODOS_LOS_PERMISOS)))).toHaveLength(total)
  })
})

describe('parseDevPermissions', () => {
  it('"*" da todos los permisos', () => {
    expect(parseDevPermissions('*')).toEqual([...TODOS_LOS_PERMISOS])
  })

  it('acepta una lista y descarta permisos desconocidos', () => {
    expect(parseDevPermissions(' pedidos.ver , inventado.ver,usuarios.ver')).toEqual([
      'pedidos.ver',
      'usuarios.ver',
    ])
  })

  it('vacío o sin definir da ninguno', () => {
    expect(parseDevPermissions('')).toEqual([])
    expect(parseDevPermissions(undefined)).toEqual([])
  })
})
