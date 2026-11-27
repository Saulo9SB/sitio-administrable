import { Permisos, type Permiso } from '@/auth/permissions'

export interface MenuItem {
  /** Nombre de la ruta (router/index.ts). */
  ruta: string
  path: string
  etiqueta: string
  /** Clase de PrimeIcons, p. ej. `pi pi-home`. */
  icono: string
  /** Sin permiso = visible para cualquier usuario con sesión. */
  permiso?: Permiso
}

export interface MenuSeccion {
  titulo: string
  items: MenuItem[]
}

/** Menú lateral completo. Cada opción declara el permiso que necesita. */
export const MENU: readonly MenuSeccion[] = [
  {
    titulo: 'General',
    items: [{ ruta: 'home', path: '/', etiqueta: 'Inicio', icono: 'pi pi-home' }],
  },
  {
    titulo: 'Sitio público',
    items: [
      {
        ruta: 'contenido-inicio',
        path: '/contenido/inicio',
        etiqueta: 'Página de inicio',
        icono: 'pi pi-image',
        permiso: Permisos.contenidoVer,
      },
      {
        ruta: 'contenido-secciones',
        path: '/contenido/secciones',
        etiqueta: 'Secciones',
        icono: 'pi pi-th-large',
        permiso: Permisos.contenidoVer,
      },
      {
        ruta: 'contenido-footer',
        path: '/contenido/footer',
        etiqueta: 'Footer',
        icono: 'pi pi-minus',
        permiso: Permisos.contenidoVer,
      },
    ],
  },
  {
    titulo: 'Tienda',
    items: [
      {
        ruta: 'pedidos',
        path: '/pedidos',
        etiqueta: 'Pedidos',
        icono: 'pi pi-shopping-cart',
        permiso: Permisos.pedidosVer,
      },
      {
        ruta: 'zonas-entrega',
        path: '/zonas-entrega',
        etiqueta: 'Zonas de entrega',
        icono: 'pi pi-map-marker',
        permiso: Permisos.configuracionVer,
      },
      {
        ruta: 'productos',
        path: '/productos',
        etiqueta: 'Productos',
        icono: 'pi pi-box',
        permiso: Permisos.productosVer,
      },
      {
        ruta: 'categorias',
        path: '/categorias',
        etiqueta: 'Categorías',
        icono: 'pi pi-tags',
        permiso: Permisos.productosVer,
      },
      {
        ruta: 'marcas',
        path: '/catalogos/marcas',
        etiqueta: 'Marcas',
        icono: 'pi pi-bookmark',
        permiso: Permisos.productosVer,
      },
      {
        ruta: 'unidades-medida',
        path: '/catalogos/unidades-medida',
        etiqueta: 'Unidades de medida',
        icono: 'pi pi-calculator',
        permiso: Permisos.productosVer,
      },
      {
        ruta: 'inventario',
        path: '/inventario',
        etiqueta: 'Inventario',
        icono: 'pi pi-warehouse',
        permiso: Permisos.inventarioVer,
      },
    ],
  },
  {
    titulo: 'Catálogos',
    items: [
      {
        ruta: 'clientes',
        path: '/clientes',
        etiqueta: 'Clientes',
        icono: 'pi pi-users',
        permiso: Permisos.clientesVer,
      },
      {
        ruta: 'empresa',
        path: '/empresa',
        etiqueta: 'Empresa y sucursales',
        icono: 'pi pi-building',
        permiso: Permisos.configuracionVer,
      },
    ],
  },
  {
    titulo: 'Administración',
    items: [
      {
        ruta: 'usuarios',
        path: '/usuarios',
        etiqueta: 'Usuarios y roles',
        icono: 'pi pi-id-card',
        permiso: Permisos.usuariosVer,
      },
      {
        ruta: 'roles',
        path: '/usuarios/roles',
        etiqueta: 'Roles y permisos',
        icono: 'pi pi-shield',
        permiso: Permisos.usuariosVer,
      },
      {
        ruta: 'tienda-config',
        path: '/configuracion/tienda',
        etiqueta: 'Tienda y pagos',
        icono: 'pi pi-shop',
        permiso: Permisos.configuracionVer,
      },
      {
        ruta: 'tipos-venta',
        path: '/configuracion/tipos-venta',
        etiqueta: 'Tipos de venta',
        icono: 'pi pi-wallet',
        permiso: Permisos.configuracionVer,
      },
      {
        ruta: 'auditoria',
        path: '/auditoria',
        etiqueta: 'Auditoría',
        icono: 'pi pi-history',
        permiso: Permisos.auditoriaVer,
      },
      {
        ruta: 'identidad',
        path: '/configuracion/identidad',
        etiqueta: 'Identidad',
        icono: 'pi pi-palette',
        permiso: Permisos.configuracionVer,
      },
    ],
  },
  {
    titulo: 'Mi cuenta',
    items: [
      // ADM-004 (D-56): verificación en dos pasos opcional; la activa cada usuario.
      {
        ruta: 'mfa',
        path: '/cuenta/seguridad',
        etiqueta: 'Seguridad de mi cuenta',
        icono: 'pi pi-lock',
      },
    ],
  },
]

/** Menú que ve un usuario: solo opciones permitidas y sin secciones vacías. */
export function menuVisible(
  puede: (permiso: Permiso | undefined) => boolean,
  menu = MENU,
): MenuSeccion[] {
  return menu
    .map((seccion) => ({ ...seccion, items: seccion.items.filter((item) => puede(item.permiso)) }))
    .filter((seccion) => seccion.items.length > 0)
}
