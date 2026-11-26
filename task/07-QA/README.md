# Calidad y pruebas transversales

20 tareas · 43.0 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [QA-001](QA-001.md) | Fixtures de pruebas de integración (empresa, sucursales, productos, existencias) | S | 3h | LOW | M1 | 10 | INF-004, DB-017 |
| [QA-002](QA-002.md) | Concurrencia: dos o más pedidos por la última unidad | S | 3h | CRITICAL | M4 | 16 | DB-039, QA-001 |
| [QA-003](QA-003.md) | Asignación de reserva entre almacenes A01→A02 | XS | 1h | HIGH | M4 | 16 | DB-039, QA-001 |
| [QA-004](QA-004.md) | Expiración: libera una vez y efectivo a domicilio no vence | XS | 1h | HIGH | M4 | 14 | DB-043, QA-001 |
| [QA-005](QA-005.md) | Webhook: idempotencia, monto distinto y pago tardío | S | 2h | CRITICAL | M6 | 18 | DB-041, INT-004 |
| [QA-006](QA-006.md) | Aislamiento por sucursal: matriz endpoints × roles | S | 4h | CRITICAL | M7 | 16 | SEC-009, API-056, API-043 |
| [QA-007](QA-007.md) | Seguridad del rol público en PostgreSQL | S | 2h | CRITICAL | M4 | 17 | DB-044, DB-034 |
| [QA-008](QA-008.md) | Usuario desactivado pierde acceso inmediato | XS | 1h | HIGH | M1 | 14 | SEC-010, API-005 |
| [QA-009](QA-009.md) | Prueba de contrato entre vistas públicas y Nuxt | S | 2h | MEDIUM | M5 | 13 | DB-007, DB-034, PUB-014 |
| [QA-010](QA-010.md) | E2E: compra para recoger en mostrador con efectivo | S | 3h | MEDIUM | M5 | 19 | PUB-033, DEP-003 |
| [QA-011](QA-011.md) | E2E: compra con tarjeta en sandbox de Mercado Pago | S | 3h | HIGH | M6 | 19 | PUB-035, INT-005 |
| [QA-012](QA-012.md) | E2E: el admin cobra y entrega un pedido | S | 2h | MEDIUM | M7 | 20 | ADM-033, QA-010 |
| [QA-013](QA-013.md) | E2E: cambio de sucursal con carrito | XS | 1.5h | LOW | M5 | 20 | PUB-024, QA-010 |
| [QA-014](QA-014.md) | Accesibilidad y Lighthouse del sitio público | S | 3h | LOW | M9 | 19 | PUB-020, PUB-033 |
| [QA-015](QA-015.md) | Pruebas de carga de catálogo y creación de pedidos (k6) | S | 3h | MEDIUM | M9 | 20 | QA-010 |
| [QA-016](QA-016.md) | Escaneo de seguridad OWASP ZAP baseline | S | 2h | MEDIUM | M9 | 20 | QA-010, ADM-033 |
| [QA-017](QA-017.md) | Revisión responsiva a 360 px (admin y público) | XS | 1.5h | LOW | M9 | 19 | ADM-033, PUB-033 |
| [QA-018](QA-018.md) | Pruebas de cliente desde la web (4 escenarios de factura) | S | 2h | HIGH | M8 | 15 | DB-038, QA-001 |
| [QA-019](QA-019.md) | Concurrencia de alta de cliente por RFC/teléfono | XS | 1h | MEDIUM | M8 | 16 | QA-018 |
| [QA-020](QA-020.md) | E2E: cambiar el tema en el admin y verlo en el sitio público | S | 2h | MEDIUM | M2 | 8 | ADM-039, ADM-040, PUB-037 |
