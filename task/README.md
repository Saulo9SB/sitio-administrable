# Plan de tareas atómicas — Sitio administrable y tienda en línea

Fuente: documentos `01`–`07` y `analisis/` de `sitio-administrable`. Prevalece `07-requerimientos-cerrados.md`; cualquier cambio de alcance se registra primero en `02-decisiones.md`.

## Resumen

- **281 tareas**, ninguna mayor a M (8 h). XS: 99 · S: 181 · M: 1
- **Esfuerzo total estimado:** 535 h (~89 días-persona efectivos de 6 h)
- **Riesgo:** CRITICAL 14 · HIGH 41 · MEDIUM 79 · LOW 147
- **Ruta crítica:** 21 tareas, 48.2 h de trabajo secuencial (duración mínima con paralelismo ilimitado)
- **Olas de entrega:** 21 (cada ola solo depende de olas anteriores; dentro de una ola todo es paralelizable)

## Cómo usar esta carpeta

1. Cada tarea es un archivo `ID.md` con tamaño, riesgo, dependencias, criterios de aceptación medibles, pruebas, documentación y checklist.
2. Una tarea = una rama = un Pull Request pequeño. No se fusiona sin sus pruebas y documentación.
3. Empieza por la **Ola 1**; toma de cada ola primero las tareas de la ruta crítica (marcadas con ★).
4. Las migraciones de BD se despliegan **antes** y por separado del código que las usa (ver DEP-002).
5. Marca el checklist dentro del archivo de cada tarea conforme avance.

## Dominios

| Carpeta | Prefijo | Tareas | Horas |
|---|---|---|---|
| [00-Infraestructura](00-Infraestructura/README.md) — Infraestructura y fundaciones | INF | 20 | 28.7 |
| [01-Base-de-datos](01-Base-de-datos/README.md) — Base de datos (EF Core + SQL versionado) | DB | 51 | 99.0 |
| [02-Seguridad](02-Seguridad/README.md) — Seguridad, identidad y permisos | SEC | 13 | 26.0 |
| [03-Backend-Admin](03-Backend-Admin/README.md) — API de administración (ASP.NET Core) | API | 70 | 125.2 |
| [04-Admin-Web](04-Admin-Web/README.md) — Aplicación de administración (Vue 3) | ADM | 42 | 89.2 |
| [05-Sitio-Publico](05-Sitio-Publico/README.md) — Sitio público (Nuxt SSR) | PUB | 38 | 72.8 |
| [06-Integraciones](06-Integraciones/README.md) — Integraciones externas (Mercado Pago, Turnstile, notificaciones) | INT | 8 | 17.8 |
| [07-QA](07-QA/README.md) — Calidad y pruebas transversales | QA | 20 | 43.0 |
| [08-Documentacion](08-Documentacion/README.md) — Documentación | DOC | 10 | 16.8 |
| [09-Despliegue](09-Despliegue/README.md) — Despliegue y puesta en producción | DEP | 9 | 17.0 |
| [10-Estetica](10-Estetica/README.md) — Módulo Estética: servicios, agenda y reservaciones (doc 08) | EST | 40 | 161.5 |
| [Backlog](Backlog/README.md) — Fuera de alcance v1 | BKL | — | — |

## Hitos

```mermaid
flowchart LR
    M0["M0: Fundaciones"]
    M1["M1: Núcleo seguro"]
    M2["M2: Contenido del sitio"]
    M3["M3: Productos, unidades, categorías e inventario por almacén"]
    M4["M4: Pedido transaccional"]
    M5["M5: Tienda pública"]
    M6["M6: Pagos con tarjeta"]
    M7["M7: Operación de pedidos en el admin y notificaciones"]
    M8["M8: Clientes fiscales y contactos"]
    M9["M9: Preparación productiva"]
    M0 --> M1 --> M3 --> M4 --> M5 --> M6 --> M7 --> M9
    M1 --> M2 --> M9
    M4 --> M8 --> M9
    M5 --> M7
```

| Hito | Objetivo | Tareas | Horas | Criterio de salida |
|---|---|---|---|---|
| **M0** | Fundaciones: repositorio, CI, entornos y secretos | 19 | 24.2 | CI en verde para los 3 proyectos; secretos fuera del repositorio; respaldo restaurado una vez |
| **M1** | Núcleo seguro: BD base, identidad, roles, aislamiento por sucursal, empresa/sucursales/almacenes | 57 | 108.5 | Login con MFA opcional (D-56); filtro por sucursal probado (SEC-009) y usuario desactivado sin acceso (QA-008) |
| **M2** | Contenido del sitio: Home, secciones, footer y sitio público de contenido | 49 | 89.2 | El Home, secciones y footer editados en el admin aparecen en el sitio público en ≤ 5 min |
| **M3** | Productos, unidades, categorías e inventario por almacén | 40 | 79.5 | Producto publicado con existencias por almacén y movimientos auditados |
| **M4** | Pedido transaccional: funciones de BD, reservas, vencimientos y configuración de tienda | 33 | 68.5 | 20 pedidos concurrentes por 1 unidad crean exactamente 1 pedido (QA-002) |
| **M5** | Tienda pública: catálogo, carrito, checkout y seguimiento | 30 | 62.2 | Compra E2E en mostrador con efectivo en staging (QA-010) |
| **M6** | Pagos con tarjeta: webhook, idempotencia y reconciliación | 6 | 14.5 | Pago con tarjeta sandbox aplicado una sola vez y reconciliado (QA-005, QA-011) |
| **M7** | Operación de pedidos en el admin y notificaciones | 20 | 40.0 | El admin cobra, entrega y cancela pedidos con inventario correcto (QA-012) |
| **M8** | Clientes fiscales y contactos | 13 | 23.5 | Los 4 escenarios de 'Necesito factura' pasan (QA-018) |
| **M9** | Preparación productiva: seguridad, carga, documentación y go-live | 14 | 25.2 | Checklist de go-live completo (DEP-009) |

## Ruta crítica

La cadena más larga de dependencias. Un retraso en cualquiera de estas tareas retrasa el proyecto completo; asígnalas primero y a la persona con más contexto.

| # | ID | Tarea | Tiempo | Acumulado |
|---|---|---|---|---|
| 1 | [INF-001](00-Infraestructura/INF-001.md) | Crear repositorio y estructura de carpetas base | 30m | 0.5 h |
| 2 | [INF-003](00-Infraestructura/INF-003.md) | Crear solución .NET 10 con proyectos Domain, Application, Infrastructure y AdminApi | 45m | 1.2 h |
| 3 | [DB-001](01-Base-de-datos/DB-001.md) | Configurar DbContext, Npgsql, snake_case y migración inicial | 1h | 2.2 h |
| 4 | [DB-009](01-Base-de-datos/DB-009.md) | Catálogo c_ClaveProdServ y c_ClaveUnidad con búsqueda trigram | 3h | 5.2 h |
| 5 | [DB-018](01-Base-de-datos/DB-018.md) | Tabla unidad de medida con reglas de decimales y semilla | 2h | 7.2 h |
| 6 | [DB-019](01-Base-de-datos/DB-019.md) | Tabla categoría con datos SAT sugeridos | 1h | 8.2 h |
| 7 | [DB-020](01-Base-de-datos/DB-020.md) | Tabla producto con SKU por secuencia, estado y código de barras | 3h | 11.2 h |
| 8 | [DB-021](01-Base-de-datos/DB-021.md) | Restricción de publicación de producto | 2h | 13.2 h |
| 9 | [DB-050](01-Base-de-datos/DB-050.md) | Relación producto_categoria (varias categorías, una principal) | 2h | 15.2 h |
| 10 | [DB-034](01-Base-de-datos/DB-034.md) | Vistas públicas de tienda | 3h | 18.2 h |
| 11 | [DB-035](01-Base-de-datos/DB-035.md) | fn_crear_pedido (1/5): validación de entrada | 3h | 21.2 h |
| 12 | [DB-036](01-Base-de-datos/DB-036.md) | fn_crear_pedido (2/5): cálculo de precios, envío y total | 2h | 23.2 h |
| 13 | [DB-037](01-Base-de-datos/DB-037.md) | fn_crear_pedido (3/5): bloqueo, asignación por almacén y reserva | 6h | 29.2 h |
| 14 | [DB-038](01-Base-de-datos/DB-038.md) | fn_crear_pedido (4/5): ligar o crear cliente con "Necesito factura" | 3h | 32.2 h |
| 15 | [DB-039](01-Base-de-datos/DB-039.md) | fn_crear_pedido (5/5): límite por teléfono, folio, token y vencimiento | 2h | 34.2 h |
| 16 | [DB-044](01-Base-de-datos/DB-044.md) | Endurecer funciones públicas (SECURITY DEFINER, search_path, GRANT) | 2h | 36.2 h |
| 17 | [PUB-032](05-Sitio-Publico/PUB-032.md) | Ruta y página de seguimiento /pedido/{token} | 3h | 39.2 h |
| 18 | [PUB-033](05-Sitio-Publico/PUB-033.md) | Instrucciones por método y botón WhatsApp | 2h | 41.2 h |
| 19 | [QA-010](07-QA/QA-010.md) | E2E: compra para recoger en mostrador con efectivo | 3h | 44.2 h |
| 20 | [QA-015](07-QA/QA-015.md) | Pruebas de carga de catálogo y creación de pedidos (k6) | 3h | 47.2 h |
| 21 | [DEP-009](09-Despliegue/DEP-009.md) | Checklist de go-live y smoke tests en producción | 1h | 48.2 h |

## Orden de entrega por olas

Dentro de cada ola todas las tareas pueden ejecutarse en paralelo. ★ = ruta crítica.

### Ola 1 — 2 tareas, 1.5 h

★[INF-001](00-Infraestructura/INF-001.md), [DOC-010](08-Documentacion/DOC-010.md)

### Ola 2 — 6 tareas, 6.2 h

★[INF-003](00-Infraestructura/INF-003.md), [DOC-002](08-Documentacion/DOC-002.md), [INF-002](00-Infraestructura/INF-002.md), [INF-005](00-Infraestructura/INF-005.md), [INF-006](00-Infraestructura/INF-006.md), [INF-007](00-Infraestructura/INF-007.md)

### Ola 3 — 13 tareas, 20.8 h

★[DB-001](01-Base-de-datos/DB-001.md), [DOC-001](08-Documentacion/DOC-001.md), [INF-004](00-Infraestructura/INF-004.md), [INF-009](00-Infraestructura/INF-009.md), [INF-010](00-Infraestructura/INF-010.md), [INF-014](00-Infraestructura/INF-014.md), [INF-015](00-Infraestructura/INF-015.md), [ADM-001](04-Admin-Web/ADM-001.md), [SEC-011](02-Seguridad/SEC-011.md), [PUB-003](05-Sitio-Publico/PUB-003.md), [SEC-013](02-Seguridad/SEC-013.md), [INT-006](06-Integraciones/INT-006.md), [INF-019](00-Infraestructura/INF-019.md)

### Ola 4 — 12 tareas, 25.0 h

★[DB-009](01-Base-de-datos/DB-009.md), [INF-008](00-Infraestructura/INF-008.md), [ADM-006](04-Admin-Web/ADM-006.md), [API-001](03-Backend-Admin/API-001.md), [DB-002](01-Base-de-datos/DB-002.md), [DB-003](01-Base-de-datos/DB-003.md), [DB-008](01-Base-de-datos/DB-008.md), [DB-010](01-Base-de-datos/DB-010.md), [ADM-013](04-Admin-Web/ADM-013.md), [PUB-005](05-Sitio-Publico/PUB-005.md), [PUB-021](05-Sitio-Publico/PUB-021.md), [INF-020](00-Infraestructura/INF-020.md)

### Ola 5 — 15 tareas, 21.5 h

★[DB-018](01-Base-de-datos/DB-018.md), [INF-011](00-Infraestructura/INF-011.md), [ADM-002](04-Admin-Web/ADM-002.md), [API-008](03-Backend-Admin/API-008.md), [DB-004](01-Base-de-datos/DB-004.md), [DB-005](01-Base-de-datos/DB-005.md), [DB-006](01-Base-de-datos/DB-006.md), [DB-011](01-Base-de-datos/DB-011.md), [DB-033](01-Base-de-datos/DB-033.md), [API-016](03-Backend-Admin/API-016.md), [PUB-001](05-Sitio-Publico/PUB-001.md), [DB-026](01-Base-de-datos/DB-026.md), [DB-028](01-Base-de-datos/DB-028.md), [DB-047](01-Base-de-datos/DB-047.md), [DB-049](01-Base-de-datos/DB-049.md)

### Ola 6 — 20 tareas, 32.2 h

★[DB-019](01-Base-de-datos/DB-019.md), [INF-012](00-Infraestructura/INF-012.md), [INF-013](00-Infraestructura/INF-013.md), [ADM-011](04-Admin-Web/ADM-011.md), [API-002](03-Backend-Admin/API-002.md), [API-011](03-Backend-Admin/API-011.md), [DB-007](01-Base-de-datos/DB-007.md), [DB-012](01-Base-de-datos/DB-012.md), [API-019](03-Backend-Admin/API-019.md), [API-021](03-Backend-Admin/API-021.md), [API-026](03-Backend-Admin/API-026.md), [API-029](03-Backend-Admin/API-029.md), [API-047](03-Backend-Admin/API-047.md), [INT-001](06-Integraciones/INT-001.md), [PUB-034](05-Sitio-Publico/PUB-034.md), [API-060](03-Backend-Admin/API-060.md), [API-066](03-Backend-Admin/API-066.md), [DB-048](01-Base-de-datos/DB-048.md), [API-068](03-Backend-Admin/API-068.md), [API-070](03-Backend-Admin/API-070.md)

### Ola 7 — 20 tareas, 39.5 h

★[DB-020](01-Base-de-datos/DB-020.md), [INF-016](00-Infraestructura/INF-016.md), [API-009](03-Backend-Admin/API-009.md), [API-067](03-Backend-Admin/API-067.md), [DB-013](01-Base-de-datos/DB-013.md), [API-015](03-Backend-Admin/API-015.md), [API-023](03-Backend-Admin/API-023.md), [API-027](03-Backend-Admin/API-027.md), [DEP-001](09-Despliegue/DEP-001.md), [PUB-002](05-Sitio-Publico/PUB-002.md), [ADM-019](04-Admin-Web/ADM-019.md), [API-030](03-Backend-Admin/API-030.md), [API-048](03-Backend-Admin/API-048.md), [INT-002](06-Integraciones/INT-002.md), [INT-003](06-Integraciones/INT-003.md), [API-061](03-Backend-Admin/API-061.md), [ADM-039](04-Admin-Web/ADM-039.md), [ADM-040](04-Admin-Web/ADM-040.md), [PUB-037](05-Sitio-Publico/PUB-037.md), [ADM-042](04-Admin-Web/ADM-042.md)

### Ola 8 — 18 tareas, 34.2 h

★[DB-021](01-Base-de-datos/DB-021.md), [INF-017](00-Infraestructura/INF-017.md), [API-010](03-Backend-Admin/API-010.md), [DB-014](01-Base-de-datos/DB-014.md), [DB-016](01-Base-de-datos/DB-016.md), [API-017](03-Backend-Admin/API-017.md), [DEP-002](09-Despliegue/DEP-002.md), [DEP-003](09-Despliegue/DEP-003.md), [DEP-004](09-Despliegue/DEP-004.md), [PUB-004](05-Sitio-Publico/PUB-004.md), [PUB-009](05-Sitio-Publico/PUB-009.md), [PUB-012](05-Sitio-Publico/PUB-012.md), [DB-022](01-Base-de-datos/DB-022.md), [DB-027](01-Base-de-datos/DB-027.md), [API-062](03-Backend-Admin/API-062.md), [API-063](03-Backend-Admin/API-063.md), [QA-020](07-QA/QA-020.md), [DB-051](01-Base-de-datos/DB-051.md)

### Ola 9 — 23 tareas, 37.0 h

★[DB-050](01-Base-de-datos/DB-050.md), [API-012](03-Backend-Admin/API-012.md), [DB-015](01-Base-de-datos/DB-015.md), [DB-017](01-Base-de-datos/DB-017.md), [SEC-001](02-Seguridad/SEC-001.md), [API-018](03-Backend-Admin/API-018.md), [API-020](03-Backend-Admin/API-020.md), [API-024](03-Backend-Admin/API-024.md), [API-028](03-Backend-Admin/API-028.md), [DEP-005](09-Despliegue/DEP-005.md), [PUB-006](05-Sitio-Publico/PUB-006.md), [PUB-007](05-Sitio-Publico/PUB-007.md), [PUB-008](05-Sitio-Publico/PUB-008.md), [PUB-010](05-Sitio-Publico/PUB-010.md), [PUB-011](05-Sitio-Publico/PUB-011.md), [API-032](03-Backend-Admin/API-032.md), [DB-023](01-Base-de-datos/DB-023.md), [DB-029](01-Base-de-datos/DB-029.md), [ADM-036](04-Admin-Web/ADM-036.md), [API-064](03-Backend-Admin/API-064.md), [DOC-009](08-Documentacion/DOC-009.md), [INF-018](00-Infraestructura/INF-018.md), [API-069](03-Backend-Admin/API-069.md)

### Ola 10 — 24 tareas, 44.2 h

★[DB-034](01-Base-de-datos/DB-034.md), [DOC-003](08-Documentacion/DOC-003.md), [QA-001](07-QA/QA-001.md), [SEC-002](02-Seguridad/SEC-002.md), [SEC-004](02-Seguridad/SEC-004.md), [SEC-007](02-Seguridad/SEC-007.md), [SEC-012](02-Seguridad/SEC-012.md), [ADM-014](04-Admin-Web/ADM-014.md), [ADM-018](04-Admin-Web/ADM-018.md), [API-022](03-Backend-Admin/API-022.md), [API-025](03-Backend-Admin/API-025.md), [ADM-022](04-Admin-Web/ADM-022.md), [API-014](03-Backend-Admin/API-014.md), [API-033](03-Backend-Admin/API-033.md), [API-036](03-Backend-Admin/API-036.md), [DB-024](01-Base-de-datos/DB-024.md), [API-013](03-Backend-Admin/API-013.md), [DB-030](01-Base-de-datos/DB-030.md), [DB-031](01-Base-de-datos/DB-031.md), [DB-032](01-Base-de-datos/DB-032.md), [DB-042](01-Base-de-datos/DB-042.md), [DB-046](01-Base-de-datos/DB-046.md), [DEP-006](09-Despliegue/DEP-006.md), [ADM-041](04-Admin-Web/ADM-041.md)

### Ola 11 — 18 tareas, 39.0 h

★[DB-035](01-Base-de-datos/DB-035.md), [API-003](03-Backend-Admin/API-003.md), [API-007](03-Backend-Admin/API-007.md), [SEC-003](02-Seguridad/SEC-003.md), [SEC-005](02-Seguridad/SEC-005.md), [SEC-008](02-Seguridad/SEC-008.md), [ADM-015](04-Admin-Web/ADM-015.md), [API-031](03-Backend-Admin/API-031.md), [API-034](03-Backend-Admin/API-034.md), [API-037](03-Backend-Admin/API-037.md), [API-038](03-Backend-Admin/API-038.md), [API-040](03-Backend-Admin/API-040.md), [DB-025](01-Base-de-datos/DB-025.md), [API-035](03-Backend-Admin/API-035.md), [DB-040](01-Base-de-datos/DB-040.md), [PUB-013](05-Sitio-Publico/PUB-013.md), [DOC-005](08-Documentacion/DOC-005.md), [DOC-006](08-Documentacion/DOC-006.md)

### Ola 12 — 15 tareas, 30.5 h

★[DB-036](01-Base-de-datos/DB-036.md), [ADM-003](04-Admin-Web/ADM-003.md), [API-004](03-Backend-Admin/API-004.md), [SEC-006](02-Seguridad/SEC-006.md), [SEC-009](02-Seguridad/SEC-009.md), [SEC-010](02-Seguridad/SEC-010.md), [ADM-016](04-Admin-Web/ADM-016.md), [ADM-020](04-Admin-Web/ADM-020.md), [ADM-023](04-Admin-Web/ADM-023.md), [API-046](03-Backend-Admin/API-046.md), [DB-045](01-Base-de-datos/DB-045.md), [PUB-014](05-Sitio-Publico/PUB-014.md), [PUB-015](05-Sitio-Publico/PUB-015.md), [PUB-016](05-Sitio-Publico/PUB-016.md), [PUB-038](05-Sitio-Publico/PUB-038.md)

### Ola 13 — 16 tareas, 36.0 h

★[DB-037](01-Base-de-datos/DB-037.md), [ADM-004](04-Admin-Web/ADM-004.md), [ADM-005](04-Admin-Web/ADM-005.md), [API-005](03-Backend-Admin/API-005.md), [API-006](03-Backend-Admin/API-006.md), [ADM-017](04-Admin-Web/ADM-017.md), [ADM-024](04-Admin-Web/ADM-024.md), [API-041](03-Backend-Admin/API-041.md), [API-049](03-Backend-Admin/API-049.md), [DB-041](01-Base-de-datos/DB-041.md), [DB-043](01-Base-de-datos/DB-043.md), [PUB-017](05-Sitio-Publico/PUB-017.md), [PUB-018](05-Sitio-Publico/PUB-018.md), [PUB-022](05-Sitio-Publico/PUB-022.md), [QA-009](07-QA/QA-009.md), [API-050](03-Backend-Admin/API-050.md)

### Ola 14 — 21 tareas, 41.2 h

★[DB-038](01-Base-de-datos/DB-038.md), [ADM-007](04-Admin-Web/ADM-007.md), [ADM-008](04-Admin-Web/ADM-008.md), [ADM-009](04-Admin-Web/ADM-009.md), [ADM-012](04-Admin-Web/ADM-012.md), [QA-008](07-QA/QA-008.md), [ADM-021](04-Admin-Web/ADM-021.md), [API-039](03-Backend-Admin/API-039.md), [API-042](03-Backend-Admin/API-042.md), [API-045](03-Backend-Admin/API-045.md), [ADM-028](04-Admin-Web/ADM-028.md), [ADM-029](04-Admin-Web/ADM-029.md), [PUB-036](05-Sitio-Publico/PUB-036.md), [QA-004](07-QA/QA-004.md), [PUB-019](05-Sitio-Publico/PUB-019.md), [PUB-023](05-Sitio-Publico/PUB-023.md), [ADM-030](04-Admin-Web/ADM-030.md), [API-051](03-Backend-Admin/API-051.md), [API-052](03-Backend-Admin/API-052.md), [API-059](03-Backend-Admin/API-059.md), [ADM-038](04-Admin-Web/ADM-038.md)

### Ola 15 — 18 tareas, 35.0 h

★[DB-039](01-Base-de-datos/DB-039.md), [ADM-025](04-Admin-Web/ADM-025.md), [API-043](03-Backend-Admin/API-043.md), [API-044](03-Backend-Admin/API-044.md), [ADM-010](04-Admin-Web/ADM-010.md), [PUB-020](05-Sitio-Publico/PUB-020.md), [PUB-024](05-Sitio-Publico/PUB-024.md), [PUB-025](05-Sitio-Publico/PUB-025.md), [ADM-031](04-Admin-Web/ADM-031.md), [ADM-032](04-Admin-Web/ADM-032.md), [ADM-035](04-Admin-Web/ADM-035.md), [API-053](03-Backend-Admin/API-053.md), [API-054](03-Backend-Admin/API-054.md), [API-056](03-Backend-Admin/API-056.md), [API-058](03-Backend-Admin/API-058.md), [API-065](03-Backend-Admin/API-065.md), [QA-018](07-QA/QA-018.md), [DEP-008](09-Despliegue/DEP-008.md)

### Ola 16 — 11 tareas, 25.0 h

★[DB-044](01-Base-de-datos/DB-044.md), [ADM-026](04-Admin-Web/ADM-026.md), [QA-002](07-QA/QA-002.md), [QA-003](07-QA/QA-003.md), [PUB-026](05-Sitio-Publico/PUB-026.md), [ADM-034](04-Admin-Web/ADM-034.md), [API-055](03-Backend-Admin/API-055.md), [API-057](03-Backend-Admin/API-057.md), [QA-006](07-QA/QA-006.md), [ADM-037](04-Admin-Web/ADM-037.md), [QA-019](07-QA/QA-019.md)

### Ola 17 — 8 tareas, 21.0 h

★[PUB-032](05-Sitio-Publico/PUB-032.md), [ADM-027](04-Admin-Web/ADM-027.md), [DOC-004](08-Documentacion/DOC-004.md), [QA-007](07-QA/QA-007.md), [PUB-027](05-Sitio-Publico/PUB-027.md), [PUB-030](05-Sitio-Publico/PUB-030.md), [INT-004](06-Integraciones/INT-004.md), [ADM-033](04-Admin-Web/ADM-033.md)

### Ola 18 — 8 tareas, 18.0 h

★[PUB-033](05-Sitio-Publico/PUB-033.md), [INT-007](06-Integraciones/INT-007.md), [PUB-028](05-Sitio-Publico/PUB-028.md), [INT-005](06-Integraciones/INT-005.md), [PUB-035](05-Sitio-Publico/PUB-035.md), [QA-005](07-QA/QA-005.md), [INT-008](06-Integraciones/INT-008.md), [DOC-007](08-Documentacion/DOC-007.md)

### Ola 19 — 6 tareas, 15.5 h

★[QA-010](07-QA/QA-010.md), [PUB-029](05-Sitio-Publico/PUB-029.md), [QA-011](07-QA/QA-011.md), [DOC-008](08-Documentacion/DOC-008.md), [QA-014](07-QA/QA-014.md), [QA-017](07-QA/QA-017.md)

### Ola 20 — 6 tareas, 11.0 h

★[QA-015](07-QA/QA-015.md), [PUB-031](05-Sitio-Publico/PUB-031.md), [QA-013](07-QA/QA-013.md), [QA-012](07-QA/QA-012.md), [DEP-007](09-Despliegue/DEP-007.md), [QA-016](07-QA/QA-016.md)

### Ola 21 — 1 tareas, 1.0 h

★[DEP-009](09-Despliegue/DEP-009.md)

## Plan sugerido de sprints (2 semanas, equipo de 2–3 personas)

| Sprint | Hitos | Enfoque | Paralelizable |
|---|---|---|---|
| 1 | M0 + inicio M1 | Repositorio, CI, BD local, Supabase/R2, DbContext, roles de BD, Identity | admin-web y public-web scaffold en paralelo a backend |
| 2 | M1 | Empresa/sucursal/almacén (BD + API + UI), permisos, filtro por sucursal, QA-006 inicial | Contenido (M2) puede iniciar en paralelo |
| 3 | M2 + M3 | Contenido del sitio completo; unidades, categorías, productos, inventario | Sitio público de contenido ↔ API de productos |
| 4 | M4 | fn_crear_pedido (5 partes), expiración, cron, pruebas de concurrencia | Config tienda y zonas (API + UI) en paralelo |
| 5 | M5 + M6 | Catálogo, carrito, checkout, seguimiento; Mercado Pago y webhook | Front público ↔ integración de pagos |
| 6 | M7 + M8 | Operación de pedidos en admin; clientes fiscales y contactos | Clientes (M8) en paralelo a pedidos (M7) |
| 7 | M9 | Seguridad, carga, accesibilidad, manuales, runbook, go-live | Documentación ↔ pruebas no funcionales |

## Lo que NO debe desplegarse junto

- **Migraciones de BD y el código que las usa:** primero la migración (compatible hacia atrás), luego API/Nuxt (DEP-002).
- **DB-044 (endurecer funciones) y PUB-030 (ruta de pedidos):** PUB-030 no se publica en producción hasta que QA-007 pase.
- **Credenciales productivas de Mercado Pago (DEP-007)** solo después de QA-011 en sandbox.
- **Cambios a vistas públicas** solo con la prueba de contrato QA-009 en verde.

## Plan de pruebas (resumen)

- **Unitarias:** validadores (RFC, CLABE, EAN/UPC, teléfono), máquina de estados del pedido, stepper decimal.
- **Base de datos (Testcontainers):** cada restricción, trigger y función; casos negativos y de límite.
- **Concurrencia/idempotencia:** QA-002, QA-004, QA-005, QA-019.
- **Seguridad:** QA-006 (aislamiento), QA-007 (rol público), QA-008 (desactivación), QA-016 (ZAP), gitleaks en CI.
- **E2E (Playwright):** QA-010, QA-011, QA-012, QA-013.
- **No funcionales:** QA-014 (Lighthouse/WCAG), QA-015 (k6), QA-017 (360 px).

## Pendientes de decisión del negocio (no bloquean el inicio)

- Confirmación legal de la política de retención/anonimización a 2 años (BKL-007).
- Si se mantendrá y auditará el **costo** del producto (BKL-008).
- Texto del aviso de privacidad (DOC-010) — bloquea el go-live, no el desarrollo.
- Plan de Supabase (gratis vs Pro) antes de operación crítica (ver análisis de arquitectura §5).

