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

## Ejecutar la API

```bash
# Una sola vez: cadena de conexión local en user-secrets (fuera del repositorio)
dotnet user-secrets set "ConnectionStrings:Sitio" "Host=localhost;Port=5444;Database=shopping_produccion;Username=shopping_produc;Password=..." --project src/Sitio.AdminApi

dotnet run --project src/Sitio.AdminApi --launch-profile http   # http://localhost:5265
```

Si falta `ConnectionStrings:Sitio`, la API **no arranca** y explica cómo configurarla (no hay `NullReferenceException` en la primera consulta). En servidores se usa la variable de entorno `ConnectionStrings__Sitio`.

## Base de datos y migraciones (DB-001)

- `SitioDbContext` (Infrastructure/Persistence) con Npgsql y **nombres en snake_case** (`EFCore.NamingConventions`): la propiedad `FechaAlta` es la columna `fecha_alta`.
- Las migraciones viven en `src/Sitio.Infrastructure/Persistence/Migrations`. Es código generado, así que los analizadores de estilo no se aplican ahí.
- `dotnet-ef` está fijado en `dotnet-tools.json` con la misma versión que EF Core; `dotnet tool restore` lo instala.

```bash
dotnet tool restore

# Crear una migración (nombre en PascalCase que describa el cambio)
dotnet ef migrations add AgregarSecciones --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi --output-dir Persistence/Migrations

# Aplicarla a la BD configurada en user-secrets
dotnet ef database update --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi

# Ver el SQL (para revisarlo en el PR)
dotnet ef migrations script --idempotent --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi
```

Reglas:
- Una migración por PR.
- Nunca editar una migración ya aplicada en un ambiente compartido.
- No desplegar una migración junto con el código que depende de ella (ver CONTRIBUTING).

En cada corrida, `MigrationTests` aplica todas las migraciones en un esquema vacío.

### Auditoría (DB-002)

Toda entidad que herede de `AuditableEntity` (Domain/Common) tiene:

| Columna | Tipo | Se llena |
|---|---|---|
| `created_at` | `timestamptz` (UTC) | Al insertar; nunca cambia después, aunque el código lo intente |
| `updated_at` | `timestamptz` (UTC) | Al insertar y en cada modificación |
| `updated_by` | `varchar(100)`, no nulo | Usuario autenticado de la petición; `system` en procesos sin usuario |

- Los valores los asigna `AuditingInterceptor` al guardar. El código de negocio no los toca.
- La configuración de cada entidad auditable llama a `builder.ConfigureAuditColumns()`.
- El usuario sale de `ICurrentUser` (Application). En la API se toma del `HttpContext`; en cualquier otro proceso es `SystemCurrentUser`.
- La hora sale de `TimeProvider`, que las pruebas reemplazan por un reloj fijo.

### Catálogos SAT (DB-008)

| Tabla | Contenido |
|---|---|
| `sat_regimen_fiscal` | c_RegimenFiscal: clave, descripción y si aplica a persona física y/o moral (19 regímenes) |
| `sat_uso_cfdi` | c_UsoCFDI: clave, descripción y física/moral (24 usos) |
| `sat_regimen_fiscal_uso_cfdi` | Compatibilidad régimen ↔ uso (columna "Régimen Fiscal Receptor" del catálogo) |

- **Fuente y versión:** los datos están en `Infrastructure/Persistence/Seeds/CatalogosSatSeed.cs` (constante `Version`).
  - Los regímenes y sus banderas vienen del documento 04 del proyecto.
  - Los usos y la compatibilidad son una transcripción del catálogo CFDI 4.0 del SAT (catCFDI), que no se pudo descargar desde esta red.
  - **Antes de producción, verificarlos contra el `catCFDI_V_40.xls` vigente.** Tampoco están los regímenes 628, 629 y 630, que el documento 04 no incluye.
- **Carga idempotente:** la migración `CatalogosSat` ejecuta `CatalogosSatSeed.UpsertSql()`, que:
  - inserta lo nuevo;
  - actualiza descripciones y banderas;
  - borra compatibilidades que ya no estén en la lista.

  Ejecutarla de nuevo no duplica filas.
- **Cuando el SAT publique cambios:** se editan las listas de `CatalogosSatSeed` y se crea una migración nueva que vuelva a llamar a `UpsertSql()`.
- **Consulta típica** (usos permitidos para un régimen): `RegimenesFiscalesUsosCfdi.Where(x => x.RegimenFiscalClave == "612")`.

## Logs (INF-014)

Serilog escribe **una línea JSON por evento** en la consola, en formato compacto:

| Campo | Contenido |
|---|---|
| `@t` | Fecha UTC |
| `@m` | Mensaje |
| `@l` | Nivel (se omite cuando es Information) |
| `@x` | Excepción |

Cada petición genera un log con:

| Propiedad | Contenido |
|---|---|
| `CorrelationId` | Valor del encabezado `X-Correlation-Id` si es válido (1 a 64 caracteres `A-Z a-z 0-9 . _ -`); si no, se genera uno nuevo. Se devuelve en la respuesta y se agrega a **todos** los logs de esa petición |
| `User` | Usuario autenticado, o `anónimo` |
| `Route` / `RequestPath` | Plantilla de la ruta y ruta real |
| `RequestMethod`, `StatusCode`, `Elapsed` | Método, código de respuesta y duración en ms |

```json
{"@t":"2026-11-24T23:03:05Z","@m":"HTTP \"GET\" \"/health\" → 200 en 5 ms","User":"anónimo","Route":"/health","StatusCode":200,"CorrelationId":"smoke-1"}
```

**Secretos:**
- Nunca se loguean los cuerpos de las peticiones.
- Además, `SensitiveDataEnricher` reemplaza por `***` el valor de cualquier propiedad cuyo nombre contenga password, contraseña, token, secret, authorization, cookie, apikey o clave. Lo hace también dentro de objetos, diccionarios y listas.

Los niveles de log se ajustan en la sección `Serilog` de `appsettings*.json`.

## Formato de errores (API-001)

Los endpoints de administración van bajo `/api/admin` (`app.MapAdminApi()`). Todos los errores se responden como **ProblemDetails** (`application/problem+json`). Siempre incluyen `correlationId`, el mismo valor que aparece en los logs y en el encabezado `X-Correlation-Id`.

| Caso | Código | Cuerpo |
|---|---|---|
| Validación (FluentValidation) | 400 | `errors` por campo, con nombres en camelCase y rutas anidadas: `{"errors":{"nombre":["Es obligatorio."],"direccion.codigoPostal":["Debe tener 5 dígitos."]}}` |
| JSON mal formado | 400 | `title` genérico |
| Regla de negocio (`BusinessRuleException`) | 409 | `code` estable en snake_case y `detail`: `{"code":"producto_sin_precio","detail":"El producto no tiene precio."}` |
| Ruta inexistente | 404 | ProblemDetails |
| Error no controlado | 500 | `title: "Ocurrió un error inesperado."`. **Nunca** incluye el mensaje, el tipo ni el stack trace. El detalle va al log con el mismo `correlationId` |

**Cómo validar un endpoint:** el validador (`AbstractValidator<T>`) va en Application y se registra solo (`AddValidatorsFromAssembly`). En el endpoint se usa `.WithValidation<T>()`:

```csharp
admin.MapPost("/productos", (CrearProducto cmd, ...) => ...).WithValidation<CrearProducto>();
```

Si el cuerpo no es válido, el endpoint no llega a ejecutarse.

## Health check (INF-015)

`GET /health`, sin autenticación:

| Estado | Código | Cuerpo |
|---|---|---|
| Todo responde | 200 | `{"status":"Healthy","components":{"database":{"status":"Healthy",...}}}` |
| La BD no responde | 503 | `{"status":"Unhealthy","components":{"database":{"status":"Unhealthy",...}}}` |

- Cada componente tiene un límite de 3 s, así que con la BD caída responde 503 en menos de 5 s.
- No expone mensajes de error ni la cadena de conexión.
- El chequeo de **R2** se agrega en API-015, cuando exista el bucket (INF-013).

## Seguridad HTTP (SEC-011)

- **CORS:** solo se aceptan los orígenes de `Cors:AllowedOrigins`. En desarrollo es `http://localhost:5173`, el admin-web. Un origen no listado no recibe `Access-Control-Allow-Origin`, ni siquiera en el preflight. En producción se configura con `Cors__AllowedOrigins__0=https://admin.<dominio>`.
- **Encabezados en todas las respuestas:**
  - `X-Content-Type-Options: nosniff`
  - `X-Frame-Options: DENY`
  - `Referrer-Policy: no-referrer`
  - `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`
  - `Cross-Origin-Resource-Policy: same-site`
- **HSTS:** `max-age` de 1 año, con subdominios, en todos los entornos salvo Development. ASP.NET no lo envía a `localhost`; por eso las pruebas usan el host `admin-api.test`.

## Pruebas

| Proyecto | Tipo | Requiere BD |
|---|---|---|
| `Sitio.Domain.Tests` | Unitarias del dominio | No |
| `Sitio.Application.Tests` | Unitarias de casos de uso | No |
| `Sitio.Integration.Tests` | Arquitectura (`Architecture`), API en memoria con `WebApplicationFactory` (`Api`) e integración con PostgreSQL (`Integration`) | Solo `Integration` |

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
