# API de administración (ASP.NET Core)

70 tareas · 125.2 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [API-001](API-001.md) | Base de API: ProblemDetails, FluentValidation y errores por campo | S | 2h | LOW | M1 | 4 | INF-003, INF-014 |
| [API-002](API-002.md) | Auditoría de cambios críticos en audit_log | S | 3h | MEDIUM | M1 | 6 | DB-033, DB-002 |
| [API-003](API-003.md) | Usuarios: listar | XS | 1h | LOW | M1 | 11 | SEC-007 |
| [API-004](API-004.md) | Usuarios: crear con contraseña temporal, rol y sucursal | S | 2h | MEDIUM | M1 | 12 | API-003, SEC-003 |
| [API-005](API-005.md) | Usuarios: desactivar y reactivar | S | 1.5h | HIGH | M1 | 13 | API-004, SEC-010 |
| [API-006](API-006.md) | Usuarios: restablecer contraseña ajena y cambiar la propia | XS | 1h | MEDIUM | M1 | 13 | API-004 |
| [API-007](API-007.md) | Roles: CRUD y asignación de permisos | S | 3h | HIGH | M1 | 11 | SEC-007 |
| [API-008](API-008.md) | Catálogos SAT y CP: endpoints de búsqueda | S | 2h | LOW | M1 | 5 | DB-008, DB-009, DB-010 |
| [API-009](API-009.md) | Empresa: listar, crear y editar con validación fiscal | S | 3h | MEDIUM | M1 | 7 | DB-012, API-001 |
| [API-010](API-010.md) | Empresa: activar y desactivar | XS | 45m | LOW | M1 | 8 | API-009 |
| [API-011](API-011.md) | Régimen capital: CRUD | XS | 45m | LOW | M1 | 6 | DB-011, API-001 |
| [API-012](API-012.md) | Sucursal: listar, crear y editar | S | 3h | MEDIUM | M1 | 9 | DB-014, API-009 |
| [API-013](API-013.md) | Sucursal: desactivar con verificación de dependencias | S | 2h | HIGH | M4 | 10 | API-012, DB-029 |
| [API-014](API-014.md) | Almacenes: listar, crear, renombrar y desactivar | S | 2h | MEDIUM | M3 | 10 | API-012, DB-023 |
| [API-015](API-015.md) | Servicio de almacenamiento R2 (subir y borrar) | S | 2h | MEDIUM | M2 | 7 | INF-013, INF-003 |
| [API-016](API-016.md) | Imágenes: validar contenido real, tamaño y dimensiones | S | 2h | HIGH | M2 | 5 | API-001 |
| [API-017](API-017.md) | Imágenes: recodificar, quitar EXIF y generar WebP 400/800/1600 | S | 3h | MEDIUM | M2 | 8 | API-016, API-015 |
| [API-018](API-018.md) | Imágenes: reemplazo y borrado de archivos en R2 | XS | 1h | LOW | M2 | 9 | API-017 |
| [API-019](API-019.md) | Home: obtener y actualizar título y objetivo | XS | 1h | LOW | M2 | 6 | DB-004, API-001 |
| [API-020](API-020.md) | Home: subir o reemplazar imagen principal con alt | S | 1.5h | LOW | M2 | 9 | API-019, API-017 |
| [API-021](API-021.md) | Secciones: listar, crear y editar | S | 2h | LOW | M2 | 6 | DB-005, API-001 |
| [API-022](API-022.md) | Secciones: eliminar con imágenes y reordenar consecutivo | S | 2h | MEDIUM | M2 | 10 | API-021, API-018 |
| [API-023](API-023.md) | Secciones: ocultar o mostrar | XS | 45m | LOW | M2 | 7 | API-021 |
| [API-024](API-024.md) | Imágenes de sección: agregar varias y editar leyenda y alt | S | 2h | LOW | M2 | 9 | API-021, API-017 |
| [API-025](API-025.md) | Imágenes de sección: reemplazar, eliminar y reordenar | S | 2h | LOW | M2 | 10 | API-024, API-018 |
| [API-026](API-026.md) | Footer: obtener y actualizar campos fijos y aviso de privacidad | S | 2h | LOW | M2 | 6 | DB-006, API-001 |
| [API-027](API-027.md) | Footer: redes sociales (alta, edición, orden, visibilidad) | S | 2h | LOW | M2 | 7 | API-026 |
| [API-028](API-028.md) | Footer: logo con alt | XS | 1h | LOW | M2 | 9 | API-026, API-017 |
| [API-029](API-029.md) | Unidades de medida: CRUD con reglas | S | 2h | LOW | M3 | 6 | DB-018, API-001 |
| [API-030](API-030.md) | Categorías: CRUD, orden y desactivación | S | 2h | LOW | M3 | 7 | DB-019, API-001 |
| [API-031](API-031.md) | Categoría: aplicar datos SAT a productos con valor anterior | S | 2h | MEDIUM | M3 | 11 | API-030, API-033 |
| [API-032](API-032.md) | Producto: alta rápida en borrador | S | 2h | LOW | M3 | 9 | DB-022, API-017 |
| [API-033](API-033.md) | Producto: editar con sugerencias SAT de categoría | S | 3h | MEDIUM | M3 | 10 | API-032, API-030 |
| [API-034](API-034.md) | Producto: publicar con lista de faltantes | XS | 1h | LOW | M3 | 11 | API-033 |
| [API-035](API-035.md) | Producto: desactivar, reactivar y descartar borrador | XS | 1h | LOW | M4 | 11 | API-033, DB-030 |
| [API-036](API-036.md) | Producto: gestión de hasta 5 imágenes | S | 2h | LOW | M3 | 10 | API-032, API-018 |
| [API-037](API-037.md) | Producto: lista con búsqueda y filtros | S | 2h | LOW | M3 | 11 | API-033 |
| [API-038](API-038.md) | Importación CSV/Excel: parseo y validación con reporte | S | 3h | MEDIUM | M3 | 11 | API-033 |
| [API-039](API-039.md) | Importación: crear borradores, publicar completos y existencias iniciales | S | 3h | MEDIUM | M3 | 14 | API-038, API-041 |
| [API-040](API-040.md) | Importación de imágenes por ZIP (nombre = SKU o código de barras) | S | 3h | MEDIUM | M3 | 11 | API-036 |
| [API-041](API-041.md) | Existencias: consultar por producto y almacén | XS | 1h | LOW | M3 | 13 | DB-023, SEC-009 |
| [API-042](API-042.md) | Inventario: registrar entrada de mercancía | S | 2h | MEDIUM | M3 | 14 | API-041, DB-025 |
| [API-043](API-043.md) | Inventario: ajuste con motivo obligatorio | S | 2h | MEDIUM | M3 | 15 | API-042 |
| [API-044](API-044.md) | Inventario: historial de movimientos | XS | 1h | LOW | M3 | 15 | API-042 |
| [API-045](API-045.md) | Existencia mínima por almacén y alertas | S | 2h | LOW | M3 | 14 | API-041 |
| [API-046](API-046.md) | Exportar catálogo y existencias a CSV/Excel | XS | 1h | LOW | M3 | 12 | API-037 |
| [API-047](API-047.md) | Configuración de tienda: obtener y actualizar | S | 2h | LOW | M4 | 6 | DB-026, API-001 |
| [API-048](API-048.md) | Métodos de pago: activar y desactivar | XS | 45m | LOW | M4 | 7 | API-047 |
| [API-049](API-049.md) | Zonas de entrega por sucursal: CRUD | S | 2h | LOW | M4 | 13 | DB-027, SEC-009 |
| [API-050](API-050.md) | Pedidos: lista con filtros | S | 2h | MEDIUM | M7 | 13 | DB-046, SEC-009 |
| [API-051](API-051.md) | Pedidos: cambios desde marca de tiempo (polling) | XS | 1h | LOW | M7 | 14 | API-050 |
| [API-052](API-052.md) | Pedidos: detalle con líneas, pagos e historial | XS | 1h | LOW | M7 | 14 | API-050, DB-032 |
| [API-053](API-053.md) | Pedidos: registrar pago manual (efectivo o SPEI) | S | 2h | HIGH | M7 | 15 | API-052, DB-045 |
| [API-054](API-054.md) | Pedidos: cambiar estado de entrega con máquina de estados | S | 2h | MEDIUM | M7 | 15 | API-052 |
| [API-055](API-055.md) | Pedidos: efectivo a domicilio — entregar y cobrar en una acción | S | 1.5h | MEDIUM | M7 | 16 | API-053, API-054 |
| [API-056](API-056.md) | Pedidos: cancelar con motivo y liberar reserva una sola vez | S | 2h | HIGH | M7 | 15 | API-052, DB-045 |
| [API-057](API-057.md) | Pedidos: atender "Pagado tras vencimiento" (surtir o reembolsar) | S | 3h | MEDIUM | M7 | 16 | API-056, API-058 |
| [API-058](API-058.md) | Pedidos: registrar reembolso | XS | 1h | MEDIUM | M7 | 15 | API-052 |
| [API-059](API-059.md) | Pedidos: resumen del día | XS | 1h | LOW | M7 | 14 | API-050 |
| [API-060](API-060.md) | Clientes: listar con búsqueda y filtros | S | 2h | LOW | M8 | 6 | DB-028, API-001 |
| [API-061](API-061.md) | Clientes: crear y editar con validación fiscal | S | 3h | MEDIUM | M8 | 7 | API-060, API-008 |
| [API-062](API-062.md) | Clientes: activar, desactivar y confirmar datos fiscales | XS | 1h | LOW | M8 | 8 | API-061 |
| [API-063](API-063.md) | Contactos: CRUD con principal único y correo para facturas | S | 2h | LOW | M8 | 8 | API-061 |
| [API-064](API-064.md) | Contactos pendientes: aprobar o rechazar | XS | 1h | MEDIUM | M8 | 9 | API-063 |
| [API-065](API-065.md) | Clientes: historial de pedidos y cambio de cliente en pedido | XS | 1h | LOW | M8 | 15 | API-061, API-052 |
| [API-066](API-066.md) | Tipos de venta: CRUD | XS | 45m | LOW | M8 | 6 | DB-028, API-001 |
| [API-067](API-067.md) | Endpoint de consulta de auditoría | XS | 1h | LOW | M1 | 7 | API-002 |
| [API-068](API-068.md) | Tema: obtener y actualizar paleta y colores | S | 2h | LOW | M2 | 6 | DB-047, API-001 |
| [API-069](API-069.md) | Identidad: subir o reemplazar el logo con texto alternativo | S | 2h | MEDIUM | M2 | 9 | API-068, API-017 |
| [API-070](API-070.md) | Marcas: CRUD, orden y desactivación | S | 2h | LOW | M3 | 6 | DB-049, API-001 |
