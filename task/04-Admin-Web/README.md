# Aplicación de administración (Vue 3)

42 tareas · 89.2 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [ADM-001](ADM-001.md) | Layout base, navegación por permisos y diseño responsivo | S | 3h | LOW | M1 | 3 | INF-006 |
| [ADM-002](ADM-002.md) | Cliente HTTP con manejo de 401, 403, 409 y errores por campo | XS | 1h | LOW | M1 | 5 | ADM-001, API-001 |
| [ADM-003](ADM-003.md) | Pantalla de login y cambio obligatorio de contraseña | S | 2h | MEDIUM | M1 | 12 | ADM-002, SEC-003 |
| [ADM-004](ADM-004.md) | Pantallas de MFA (enrolar y verificar) en "Seguridad de mi cuenta" (D-56) | S | 2h | MEDIUM | M1 | 13 | ADM-003, SEC-006 |
| [ADM-005](ADM-005.md) | Guardas de ruta y store de sesión y permisos | XS | 1h | MEDIUM | M1 | 13 | ADM-003 |
| [ADM-006](ADM-006.md) | Componentes comunes: confirmación modal, badges y estados vacíos | XS | 1h | LOW | M1 | 4 | ADM-001 |
| [ADM-007](ADM-007.md) | Usuarios: lista y formulario | S | 3h | LOW | M1 | 14 | ADM-005, API-005, API-006 |
| [ADM-008](ADM-008.md) | Roles: editor de permisos | S | 2h | LOW | M1 | 14 | ADM-005, API-007 |
| [ADM-009](ADM-009.md) | Empresa: lista y formulario con listas dependientes | S | 3h | LOW | M1 | 14 | ADM-005, API-009, API-010 |
| [ADM-010](ADM-010.md) | Sucursales y almacenes: lista, formulario y detalle | S | 3h | LOW | M4 | 15 | ADM-009, API-012, API-013, API-014 |
| [ADM-011](ADM-011.md) | Componentes de búsqueda SAT y selector CP→colonia | S | 3h | LOW | M1 | 6 | ADM-001, API-008 |
| [ADM-012](ADM-012.md) | Auditoría: 'modificado por' y vista de auditoría | XS | 1h | LOW | M1 | 14 | ADM-005, API-067 |
| [ADM-013](ADM-013.md) | Componente de subida de imágenes con validación previa y progreso | S | 2h | LOW | M2 | 4 | ADM-001 |
| [ADM-014](ADM-014.md) | Home: editor con vista previa | S | 2h | LOW | M2 | 10 | ADM-013, API-020 |
| [ADM-015](ADM-015.md) | Secciones: lista con reordenar (arrastrar y botones) | S | 2h | LOW | M2 | 11 | ADM-006, API-022, API-023 |
| [ADM-016](ADM-016.md) | Sección: editor de título, texto, diseño y visibilidad | XS | 1.5h | LOW | M2 | 12 | ADM-015 |
| [ADM-017](ADM-017.md) | Sección: gestión de imágenes (leyenda, alt, reemplazar, eliminar, ordenar) | S | 3h | LOW | M2 | 13 | ADM-016, ADM-013, API-025 |
| [ADM-018](ADM-018.md) | Footer: editor con redes ordenables y vista previa | S | 3h | LOW | M2 | 10 | ADM-013, API-027, API-028 |
| [ADM-019](ADM-019.md) | Unidades de medida: CRUD | XS | 1.5h | LOW | M3 | 7 | ADM-011, API-029 |
| [ADM-020](ADM-020.md) | Categorías: CRUD con datos SAT y aplicar a productos | S | 2h | LOW | M3 | 12 | ADM-011, API-031 |
| [ADM-021](ADM-021.md) | Productos: lista con filtros y lector de código de barras | S | 3h | LOW | M3 | 14 | ADM-005, API-037 |
| [ADM-022](ADM-022.md) | Producto: alta rápida | S | 1.5h | LOW | M3 | 10 | ADM-013, API-032 |
| [ADM-023](ADM-023.md) | Producto: formulario completo y publicar con faltantes | S | 3h | LOW | M3 | 12 | ADM-022, API-034 |
| [ADM-024](ADM-024.md) | Producto: galería de imágenes | XS | 1.5h | LOW | M3 | 13 | ADM-023, API-036 |
| [ADM-025](ADM-025.md) | Importar y exportar productos | S | 3h | LOW | M3 | 15 | ADM-021, API-039, API-040, API-046 |
| [ADM-026](ADM-026.md) | Inventario: existencias, entrada y ajuste | S | 3h | LOW | M3 | 16 | ADM-021, API-043 |
| [ADM-027](ADM-027.md) | Inventario: historial de movimientos y alertas de mínimo | S | 2h | LOW | M3 | 17 | ADM-026, API-044, API-045 |
| [ADM-028](ADM-028.md) | Configuración de tienda y métodos de pago | S | 2h | LOW | M4 | 14 | ADM-005, API-047, API-048 |
| [ADM-029](ADM-029.md) | Zonas de entrega por sucursal | S | 2h | LOW | M4 | 14 | ADM-011, API-049 |
| [ADM-030](ADM-030.md) | Pedidos: lista con filtros | S | 3h | LOW | M7 | 14 | ADM-006, API-050 |
| [ADM-031](ADM-031.md) | Pedidos: actualización cada 30 s con aviso visual y sonoro | S | 2h | MEDIUM | M7 | 15 | ADM-030, API-051 |
| [ADM-032](ADM-032.md) | Pedido: panel de detalle con historial | S | 2h | LOW | M7 | 15 | ADM-030, API-052 |
| [ADM-033](ADM-033.md) | Pedido: acciones (cobrar, entrega, cancelar, reembolsar, pago tardío) | S | 3h | MEDIUM | M7 | 17 | ADM-032, API-055, API-056, API-057, API-058 |
| [ADM-034](ADM-034.md) | Pedido: nota imprimible y botones llamar y WhatsApp | XS | 1.5h | LOW | M7 | 16 | ADM-032 |
| [ADM-035](ADM-035.md) | Resumen del día | XS | 1h | LOW | M7 | 15 | ADM-030, API-059 |
| [ADM-036](ADM-036.md) | Clientes: lista y formulario fiscal | S | 3h | LOW | M8 | 9 | ADM-011, API-061, API-062 |
| [ADM-037](ADM-037.md) | Clientes: contactos, pendientes e historial de pedidos | S | 3h | LOW | M8 | 16 | ADM-036, API-063, API-064, API-065 |
| [ADM-038](ADM-038.md) | Tipos de venta | XS | 45m | LOW | M8 | 14 | ADM-005, API-066 |
| [ADM-039](ADM-039.md) | Pantalla Identidad: colores y logo con vista previa en vivo | S | 3h | LOW | M2 | 7 | API-068, INF-020, ADM-006 |
| [ADM-040](ADM-040.md) | Aplicar el tema al admin en tiempo real (PrimeVue) | XS | 1h | LOW | M2 | 7 | INF-019, API-068 |
| [ADM-041](ADM-041.md) | Logo del negocio: carga en la pantalla Identidad y uso en el encabezado del admin | XS | 1h | LOW | M2 | 10 | ADM-039, API-069, ADM-013 |
| [ADM-042](ADM-042.md) | Marcas: pantalla de catálogo (lista, formulario y orden) | S | 2h | LOW | M3 | 7 | API-070, ADM-006 |
