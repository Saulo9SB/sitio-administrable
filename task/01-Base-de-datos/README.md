# Base de datos (EF Core + SQL versionado)

51 tareas · 99.0 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [DB-001](DB-001.md) | Configurar DbContext, Npgsql, snake_case y migración inicial | XS | 1h | LOW | M1 | 3 | INF-003, INF-005 |
| [DB-002](DB-002.md) | Entidad base auditable e interceptor de SaveChanges | S | 2h | LOW | M1 | 4 | DB-001 |
| [DB-003](DB-003.md) | Roles de BD: rol_admin_api y rol_public con privilegios mínimos | S | 2h | CRITICAL | M1 | 4 | DB-001 |
| [DB-004](DB-004.md) | Tabla site_settings (Home) con registro único y semilla | XS | 45m | LOW | M1 | 5 | DB-002 |
| [DB-005](DB-005.md) | Tablas section y section_image con layout y orden | S | 2h | LOW | M1 | 5 | DB-002 |
| [DB-006](DB-006.md) | Tablas footer_settings y social_link | XS | 1h | LOW | M1 | 5 | DB-002 |
| [DB-007](DB-007.md) | Vista v_public_page y GRANT a rol_public | S | 2h | MEDIUM | M1 | 6 | DB-003, DB-004, DB-005, DB-006 |
| [DB-008](DB-008.md) | Catálogos SAT régimen fiscal, uso CFDI y compatibilidades con semilla | S | 2h | LOW | M1 | 4 | DB-001 |
| [DB-009](DB-009.md) | Catálogo c_ClaveProdServ y c_ClaveUnidad con búsqueda trigram | S | 3h | LOW | M1 | 4 | DB-001 |
| [DB-010](DB-010.md) | Catálogo de códigos postales y colonias (SEPOMEX) | S | 3h | LOW | M1 | 4 | DB-001 |
| [DB-011](DB-011.md) | Catálogo régimen capital administrable con semilla | XS | 30m | LOW | M1 | 5 | DB-002 |
| [DB-012](DB-012.md) | Tabla empresa con RFC, régimen y restricciones | S | 2h | LOW | M1 | 6 | DB-008, DB-011 |
| [DB-013](DB-013.md) | Tabla sucursal con dirección, horario, CP y encargado | S | 1.5h | LOW | M1 | 7 | DB-012 |
| [DB-014](DB-014.md) | Tabla almacén y creación automática de A01 por trigger | S | 3h | HIGH | M1 | 8 | DB-013 |
| [DB-015](DB-015.md) | Trigger de protección del A01 | S | 2h | HIGH | M1 | 9 | DB-014 |
| [DB-016](DB-016.md) | Tablas de Identity, sucursal por usuario y permisos | S | 3h | HIGH | M1 | 8 | DB-013 |
| [DB-017](DB-017.md) | Semilla de roles mínimos y permisos | XS | 1h | MEDIUM | M1 | 9 | DB-016 |
| [DB-018](DB-018.md) | Tabla unidad de medida con reglas de decimales y semilla | S | 2h | LOW | M3 | 5 | DB-009 |
| [DB-019](DB-019.md) | Tabla categoría con datos SAT sugeridos | XS | 1h | LOW | M3 | 6 | DB-009, DB-018 |
| [DB-020](DB-020.md) | Tabla producto con SKU por secuencia, estado y código de barras | S | 3h | MEDIUM | M3 | 7 | DB-019 |
| [DB-021](DB-021.md) | Restricción de publicación de producto | S | 2h | MEDIUM | M3 | 8 | DB-020 |
| [DB-022](DB-022.md) | Tabla imagen de producto (máximo 5, una principal) | XS | 1h | LOW | M3 | 8 | DB-020 |
| [DB-023](DB-023.md) | Tabla existencia por producto y almacén | S | 2h | HIGH | M3 | 9 | DB-014, DB-020 |
| [DB-024](DB-024.md) | Tabla movimiento de inventario | XS | 1h | MEDIUM | M3 | 10 | DB-023, DB-016 |
| [DB-025](DB-025.md) | Función interna fn_aplicar_movimiento | S | 3h | HIGH | M3 | 11 | DB-024 |
| [DB-026](DB-026.md) | Tablas de configuración de tienda y métodos de pago | XS | 1h | LOW | M4 | 5 | DB-002 |
| [DB-027](DB-027.md) | Tabla zona de entrega por sucursal | XS | 1h | LOW | M4 | 8 | DB-013, DB-010 |
| [DB-028](DB-028.md) | Tablas cliente, contacto y tipo de venta | S | 3h | HIGH | M4 | 5 | DB-008, DB-010 |
| [DB-029](DB-029.md) | Tabla pedido con folio, token y estados independientes | S | 2h | HIGH | M4 | 9 | DB-013, DB-026, DB-027 |
| [DB-030](DB-030.md) | Tablas línea de pedido y suministro por almacén | XS | 1h | MEDIUM | M4 | 10 | DB-029, DB-023 |
| [DB-031](DB-031.md) | Tablas pago y reembolso | XS | 1h | HIGH | M4 | 10 | DB-029 |
| [DB-032](DB-032.md) | Tabla historial de pedido | XS | 45m | LOW | M4 | 10 | DB-029 |
| [DB-033](DB-033.md) | Tabla audit_log genérica | XS | 45m | LOW | M1 | 5 | DB-002 |
| [DB-034](DB-034.md) | Vistas públicas de tienda | S | 3h | CRITICAL | M4 | 10 | DB-003, DB-021, DB-023, DB-027, DB-026 |
| [DB-035](DB-035.md) | fn_crear_pedido (1/5): validación de entrada | S | 3h | HIGH | M4 | 11 | DB-029, DB-030, DB-034 |
| [DB-036](DB-036.md) | fn_crear_pedido (2/5): cálculo de precios, envío y total | S | 2h | HIGH | M4 | 12 | DB-035 |
| [DB-037](DB-037.md) | fn_crear_pedido (3/5): bloqueo, asignación por almacén y reserva | M | 6h | CRITICAL | M4 | 13 | DB-036, DB-025 |
| [DB-038](DB-038.md) | fn_crear_pedido (4/5): ligar o crear cliente con "Necesito factura" | S | 3h | HIGH | M4 | 14 | DB-037, DB-028 |
| [DB-039](DB-039.md) | fn_crear_pedido (5/5): límite por teléfono, folio, token y vencimiento | S | 2h | MEDIUM | M4 | 15 | DB-038 |
| [DB-040](DB-040.md) | fn_consultar_pedido_token | XS | 1h | HIGH | M4 | 11 | DB-029, DB-030 |
| [DB-041](DB-041.md) | fn_registrar_pago_mp idempotente | S | 4h | CRITICAL | M4 | 13 | DB-031, DB-045 |
| [DB-042](DB-042.md) | fn_reintentar_pago | XS | 1h | MEDIUM | M4 | 10 | DB-029 |
| [DB-043](DB-043.md) | fn_expirar_pedidos | S | 3h | HIGH | M4 | 13 | DB-045, DB-029 |
| [DB-044](DB-044.md) | Endurecer funciones públicas (SECURITY DEFINER, search_path, GRANT) | S | 2h | CRITICAL | M4 | 16 | DB-039, DB-040, DB-041, DB-042, DB-043 |
| [DB-045](DB-045.md) | Funciones de autoridad de inventario: convertir reserva a venta y liberar | S | 3h | HIGH | M4 | 12 | DB-025, DB-030 |
| [DB-046](DB-046.md) | Índices para consultas del admin | S | 2h | LOW | M7 | 10 | DB-029, DB-020 |
| [DB-047](DB-047.md) | Tablas paleta_tema y tema_configuracion con semilla de paletas | S | 2h | LOW | M2 | 5 | DB-002 |
| [DB-048](DB-048.md) | Vista pública v_public_tema y permiso a rol_public | XS | 45m | MEDIUM | M2 | 6 | DB-047, DB-003 |
| [DB-049](DB-049.md) | Tabla marca (catálogo de marcas de producto) | XS | 1h | LOW | M3 | 5 | DB-002 |
| [DB-050](DB-050.md) | Relación producto_categoria (varias categorías, una principal) | S | 2h | MEDIUM | M3 | 9 | DB-021 |
| [DB-051](DB-051.md) | Relación producto_marca (varias marcas por producto) | XS | 1h | LOW | M3 | 8 | DB-020, DB-049 |
