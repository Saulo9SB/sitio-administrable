# Infraestructura y fundaciones

20 tareas · 28.7 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [INF-001](INF-001.md) | Crear repositorio y estructura de carpetas base | XS | 30m | LOW | M0 | 1 | — |
| [INF-002](INF-002.md) | Agregar .gitignore, .editorconfig y plantilla de Pull Request | XS | 30m | LOW | M0 | 2 | INF-001 |
| [INF-003](INF-003.md) | Crear solución .NET 10 con proyectos Domain, Application, Infrastructure y AdminApi | XS | 45m | LOW | M0 | 2 | INF-001 |
| [INF-004](INF-004.md) | Crear proyectos de prueba xUnit y prueba de arquitectura | S | 2h | LOW | M0 | 3 | INF-003 |
| [INF-005](INF-005.md) | docker-compose con PostgreSQL 16 local | XS | 45m | LOW | M0 | 2 | INF-001 |
| [INF-006](INF-006.md) | Scaffold admin-web (Vue 3 + TS + Vite + Pinia + Router + PrimeVue) | S | 2h | LOW | M0 | 2 | INF-001 |
| [INF-007](INF-007.md) | Scaffold public-web (Nuxt + TS + preset Cloudflare) | S | 1.5h | LOW | M0 | 2 | INF-001 |
| [INF-008](INF-008.md) | CI de backend: build y pruebas en GitHub Actions | S | 1.5h | LOW | M0 | 4 | INF-004 |
| [INF-009](INF-009.md) | CI de admin-web: lint, typecheck, test y build | XS | 45m | LOW | M0 | 3 | INF-006 |
| [INF-010](INF-010.md) | CI de public-web: lint, typecheck, test y build | XS | 45m | LOW | M0 | 3 | INF-007 |
| [INF-011](INF-011.md) | Gestión de secretos: User Secrets, .env.example y gitleaks en CI | S | 1.5h | MEDIUM | M0 | 5 | INF-008 |
| [INF-012](INF-012.md) | Crear proyectos Supabase (dev y prod) y documentar conexión por pooler | XS | 45m | MEDIUM | M0 | 6 | INF-011 |
| [INF-013](INF-013.md) | Crear bucket R2, dominio de imágenes y llaves con permiso acotado | S | 1.5h | MEDIUM | M0 | 6 | INF-011 |
| [INF-014](INF-014.md) | Logging estructurado con Serilog y correlation id | S | 2h | LOW | M0 | 3 | INF-003 |
| [INF-015](INF-015.md) | Health check de admin-api (BD y R2) | XS | 45m | LOW | M0 | 3 | INF-003, INF-005 |
| [INF-016](INF-016.md) | Respaldo diario pg_dump cifrado a R2 con retención de 7 días | S | 3h | HIGH | M0 | 7 | INF-012, INF-013 |
| [INF-017](INF-017.md) | Prueba de restauración del respaldo en BD vacía | S | 2h | HIGH | M0 | 8 | INF-016 |
| [INF-018](INF-018.md) | Monitoreo externo de disponibilidad | XS | 45m | LOW | M9 | 9 | DEP-003, DEP-004 |
| [INF-019](INF-019.md) | Paquete compartido de tema: escala de color OKLCH y tokens semánticos | S | 3h | MEDIUM | M2 | 3 | INF-006, INF-007 |
| [INF-020](INF-020.md) | Contraste garantizado: ajuste automático y pruebas de propiedades | S | 2.5h | MEDIUM | M2 | 4 | INF-019 |
