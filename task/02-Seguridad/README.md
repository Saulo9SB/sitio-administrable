# Seguridad, identidad y permisos

13 tareas · 26.0 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [SEC-001](SEC-001.md) | Configurar ASP.NET Identity con cookie segura | S | 2h | HIGH | M1 | 9 | DB-016 |
| [SEC-002](SEC-002.md) | Login y logout con bloqueo y rate limiting | S | 3h | HIGH | M1 | 10 | SEC-001 |
| [SEC-003](SEC-003.md) | Política de contraseña y cambio obligatorio de temporal | XS | 1h | MEDIUM | M1 | 11 | SEC-002 |
| [SEC-004](SEC-004.md) | Comando de instalación del primer Administrador | S | 2h | MEDIUM | M1 | 10 | SEC-001, DB-017 |
| [SEC-005](SEC-005.md) | MFA TOTP: enrolamiento con código QR | S | 3h | MEDIUM | M1 | 11 | SEC-002 |
| [SEC-006](SEC-006.md) | MFA opcional, con obligatoriedad configurable para el Administrador (D-56) | S | 2h | HIGH | M1 | 12 | SEC-005 |
| [SEC-007](SEC-007.md) | Autorización por permiso en el backend | S | 3h | HIGH | M1 | 10 | SEC-001, DB-017 |
| [SEC-008](SEC-008.md) | Revalidar usuario, sucursal y permisos contra BD por petición | S | 3h | CRITICAL | M1 | 11 | SEC-007 |
| [SEC-009](SEC-009.md) | Filtro global de EF Core por sucursal | S | 3h | CRITICAL | M1 | 12 | SEC-008, DB-014 |
| [SEC-010](SEC-010.md) | Invalidar sesiones al desactivar usuario o cambiar permisos | XS | 1h | HIGH | M1 | 12 | SEC-008 |
| [SEC-011](SEC-011.md) | CORS restrictivo, HSTS y encabezados de seguridad en la API | XS | 1h | MEDIUM | M1 | 3 | INF-003 |
| [SEC-012](SEC-012.md) | Protección antiforgery (CSRF) para la SPA | XS | 1h | MEDIUM | M1 | 10 | SEC-001 |
| [SEC-013](SEC-013.md) | Encabezados de seguridad en Nuxt y regla de rate limit de Cloudflare | XS | 1h | MEDIUM | M2 | 3 | INF-007 |
