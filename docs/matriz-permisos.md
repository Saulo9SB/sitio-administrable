# Matriz de permisos por rol (DOC-003)

Fuente: doc 07 §5 y D-28/D-44.

- **Dónde vive en el código.** La semilla está en `backend/src/Sitio.Infrastructure/Persistence/Seeds/SeguridadSeed.cs`, y qué permiso pide cada ruta, en `backend/src/Sitio.AdminApi/Security/Permisos.cs`.
- **Prueba de sincronía.** `MatrizPermisosTests` falla si este documento y el código se separan.
- **Lo que ve la interfaz.** El admin-web solo oculta opciones; quien autoriza es la API (403).

> ⚠️ **Pendiente de aprobación del negocio.** La semilla aplica esta matriz, pero el negocio todavía no la firma. Cualquier cambio se hace aquí y en la semilla, en el mismo PR.

## Permisos por rol

El **Administrador** es el rol de sistema: tiene todos los permisos sin marcarlos, ve todas las sucursales y es el único que gestiona usuarios, roles, empresa y sucursales. Los demás roles ven solo su sucursal y el Administrador los puede editar.

| Permiso | Encargado | Vendedor | Almacenista |
|---|---|---|---|
| contenido.ver | | | |
| contenido.editar | | | |
| pedidos.ver | ✓ | ✓ | |
| pedidos.gestionar | ✓ | ✓ | |
| pedidos.marcar_pagado | ✓ | | |
| productos.ver | ✓ | ✓ | ✓ |
| productos.editar | ✓ | | |
| inventario.ver | ✓ | | ✓ |
| inventario.ajustar | ✓ | | ✓ |
| clientes.ver | ✓ | ✓ | |
| clientes.editar | ✓ | | |
| configuracion.ver | | | |
| configuracion.editar | | | |
| usuarios.ver | | | |
| usuarios.editar | | | |
| auditoria.ver | | | |

## Permiso que pide cada ruta de la API

GET pide el de lectura; POST, PUT, PATCH y DELETE, el de escritura.

| Ruta (`/api/admin…`) | Lectura | Escritura |
|---|---|---|
| `/home`, `/footer`, `/sections`, `/section-images` | contenido.ver | contenido.editar |
| `/tema` (PUT), `/tema/logo` (PUT), `/tema/paletas`, `/store-settings`, `/payment-methods` | configuracion.ver | configuracion.editar |
| `/empresas`, `/sucursales`, `/almacenes`, `/catalogos/regimen-capital` | configuracion.ver | configuracion.editar |
| `/sale-types`, `/delivery-zones` | configuracion.ver | configuracion.editar |
| `/products`, `/marcas`, `/categories`, `/unidades-medida` | productos.ver | productos.editar |
| `/audit` | auditoria.ver | auditoria.ver |
| `/users`, `/roles`, `/permisos` | usuarios.ver | usuarios.editar |
| `/inventory` | inventario.ver | inventario.ajustar |
| `/customers`, `/contacts` | clientes.ver | clientes.editar |
| `/orders` | pedidos.ver | pedidos.gestionar |
| `/orders/{id:guid}/payments`, `/orders/{id:guid}/deliver-and-pay` (API-053/055) | pedidos.ver | pedidos.marcar_pagado |
| `/orders/{id:guid}/refund`, `/orders/{id:guid}/late-payment` (API-058/057) | pedidos.ver | pedidos.marcar_pagado |

Entregar un pedido sin pago (`PUT /orders/{id}/fulfillment` con `motivo`, excepción administrativa de API-054) además pide `pedidos.marcar_pagado`; sin él, 403.

Cambiar el cliente de un pedido (`PUT /orders/{id}/customer`, API-065) pide `pedidos.gestionar`. Ver los pedidos de un cliente (`GET /customers/{id}/orders`) pide `clientes.ver` y además `pedidos.ver`; sin él, 403.

**Solo piden sesión:** `/auth/*` (el login, ni eso), `GET /tema` (el admin lo necesita para pintarse), `POST /imagenes/validar` y las consultas `GET /catalogos/sat/*` y `GET /catalogos/cp/*` (API-008: catálogos de solo lectura que usan varios módulos).
