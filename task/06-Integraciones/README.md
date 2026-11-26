# Integraciones externas (Mercado Pago, Turnstile, notificaciones)

8 tareas · 17.8 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [INT-001](INT-001.md) | Cuenta de pruebas de Mercado Pago y credenciales por ambiente | XS | 45m | MEDIUM | M5 | 6 | INF-011 |
| [INT-002](INT-002.md) | Crear preferencia de Checkout Pro | S | 3h | HIGH | M5 | 7 | INT-001, PUB-001 |
| [INT-003](INT-003.md) | Webhook: validar firma y timestamp | S | 2h | CRITICAL | M6 | 7 | INT-001, INF-007 |
| [INT-004](INT-004.md) | Webhook: consultar pago y registrar de forma idempotente | S | 3h | CRITICAL | M6 | 17 | INT-003, DB-044 |
| [INT-005](INT-005.md) | Reconciliación periódica de pagos pendientes | S | 3h | HIGH | M6 | 18 | INT-004, PUB-036 |
| [INT-006](INT-006.md) | Cloudflare Turnstile: widget y verificación en servidor | XS | 1.5h | MEDIUM | M5 | 3 | INF-007 |
| [INT-007](INT-007.md) | Límite de pedidos por IP configurable | XS | 1.5h | MEDIUM | M5 | 18 | PUB-030 |
| [INT-008](INT-008.md) | Notificación por Telegram de pedidos nuevos o pagados (fuera del flujo) | S | 3h | LOW | M7 | 18 | PUB-030, INT-004 |
