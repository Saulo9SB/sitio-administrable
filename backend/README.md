# backend

API de administración en ASP.NET Core 10 (EF Core + PostgreSQL). Es la única pieza que escribe contenido, catálogos e inventario desde el admin.

## Proyectos

```mermaid
flowchart RL
    API[Sitio.AdminApi] --> INF[Sitio.Infrastructure] --> APP[Sitio.Application] --> DOM[Sitio.Domain]
```

| Proyecto | Responsabilidad | Puede depender de |
|---|---|---|
| `Sitio.Domain` | Entidades y reglas de negocio puras | Nada (ni EF Core, ni ASP.NET, ni Npgsql) |
| `Sitio.Application` | Casos de uso, DTOs, validaciones | Domain |
| `Sitio.Infrastructure` | EF Core + Npgsql, almacenamiento R2 | Application, Domain |
| `Sitio.AdminApi` | Endpoints HTTP, autenticación | Infrastructure (y transitivamente las demás) |

Las reglas se verifican en `tests/Sitio.Integration.Tests/Architecture/LayerDependencyTests.cs`: si una capa interna referencia a una externa, `dotnet test` falla.

## Configuración común

- `global.json`: SDK 10.0.x (`rollForward: latestFeature`).
- `Directory.Build.props`: `net10.0`, nullable, analizadores `latest-recommended`, **advertencias como errores** y auditoría de vulnerabilidades NuGet.
- `nuget.config`: solo nuget.org, para que el build sea igual en cualquier máquina y en CI.

## Pruebas

| Proyecto | Tipo | Requiere BD |
|---|---|---|
| `Sitio.Domain.Tests` | Unitarias del dominio | No |
| `Sitio.Application.Tests` | Unitarias de casos de uso | No |
| `Sitio.Integration.Tests` | Arquitectura (`Category=Architecture`) e integración con el PostgreSQL local (`Category=Integration`) | Solo las de integración |

```bash
dotnet test --filter "Category!=Integration"   # rápido, sin base de datos
dotnet test --filter "Category=Integration"    # usa la variable SITIO_TEST_DB
dotnet test                                    # todo
```

Las pruebas de BD usan `PostgreSqlFixture`: lee la cadena de `SITIO_TEST_DB`, crea un esquema `test_xxxxxxxx` por corrida (con `search_path` apuntando a él) y lo borra al terminar. Si la variable no existe, las pruebas fallan con un mensaje que lo explica.

`LocalDatabaseTests` también verifica que la base **no** esté en modo Oracle de EDB (tipo `DATE` estándar, `NULL || 'x'` = `NULL`) y que existan las extensiones requeridas.

> Aserciones: se usa `Assert` de xUnit. No se usa FluentAssertions porque desde la v8 requiere licencia comercial.

## Integración continua

Workflow: [`.github/workflows/backend.yml`](../.github/workflows/backend.yml) (INF-008).

| Cuándo | Qué hace |
|---|---|
| Cada PR que toca `backend/`, `db/` o el propio workflow; push a `main`; manual | `restore` → `build -c Release` (advertencias como errores, auditoría NuGet) → `dotnet test` con todas las categorías |

- Las pruebas de integración corren contra un servicio **`postgres:17`** (la versión de Supabase), no contra el EDB 11 local (D-50). Así se detectan diferencias de versión aunque en local pasen.
- Antes de las pruebas aplica [`db/extensions.sql`](../db/extensions.sql), la misma lista de extensiones que usa `db/setup-local.sql`.
- Los resultados `.trx` se publican como artefacto `test-results` aunque el job falle.
- **Bloqueo del merge:** se activa en GitHub, en *Settings → Branches → main*: "Require status checks to pass" con el check `build y pruebas`. Requiere que el repositorio ya esté en GitHub (pendiente de INF-001).
