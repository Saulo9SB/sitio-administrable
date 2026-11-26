# Despliegue y puesta en producción

9 tareas · 17.0 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [DEP-001](DEP-001.md) | Ambiente staging (Supabase dev, R2 dev, Cloudflare preview) | S | 2h | MEDIUM | M2 | 7 | INF-012, INF-013 |
| [DEP-002](DEP-002.md) | Pipeline de migraciones EF (bundle) con aprobación manual | S | 3h | HIGH | M2 | 8 | DEP-001, DB-001 |
| [DEP-003](DEP-003.md) | Despliegue de Nuxt a Cloudflare (staging y producción) | S | 2h | MEDIUM | M2 | 8 | DEP-001, INF-010 |
| [DEP-004](DEP-004.md) | Despliegue de admin-api (App Service o equivalente) | S | 3h | MEDIUM | M2 | 8 | DEP-001, INF-008, INF-015 |
| [DEP-005](DEP-005.md) | Despliegue de admin-web | XS | 1h | LOW | M2 | 9 | DEP-004, INF-009 |
| [DEP-006](DEP-006.md) | Dominio, DNS y HTTPS/HSTS | XS | 1h | MEDIUM | M9 | 10 | DEP-003, DEP-005 |
| [DEP-007](DEP-007.md) | Mercado Pago producción: credenciales y URL de webhook | XS | 1h | HIGH | M9 | 20 | DEP-006, QA-011 |
| [DEP-008](DEP-008.md) | Carga inicial de datos de producción | S | 3h | MEDIUM | M9 | 15 | DEP-002, API-039, SEC-004 |
| [DEP-009](DEP-009.md) | Checklist de go-live y smoke tests en producción | XS | 1h | HIGH | M9 | 21 | DEP-007, DEP-008, QA-014, QA-015, QA-016, INF-018, DOC-010 |
