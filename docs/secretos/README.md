# Secretos: inventario, dónde vive cada uno y cómo se protegen

> Tarea INF-011. Mientras el proyecto corre solo en `localhost`, los secretos de nube
> (Supabase, R2, Mercado Pago producción) **aún no existen**; se crean al final del proyecto.

## Reglas

1. **Ningún valor real va al repositorio**: ni en código, ni en `appsettings*.json`, ni en documentación.
2. Las plantillas (`.env.example`, `public-web/.dev.vars.example`) solo llevan **nombres**, sin valores.
3. Cada ambiente tiene **sus propias credenciales**: local, staging y producción nunca comparten llaves.
4. Los permisos son mínimos: cada llave solo puede hacer lo que su aplicación necesita.
5. El check **`gitleaks`** del CI revisa el historial completo de cada PR y bloquea el merge si encuentra un secreto.

## Inventario

| Secreto | Lo usa | Local (ahora) | Nube (al final del proyecto) | Lo crea |
|---|---|---|---|---|
| `SITIO_TEST_DB` | Pruebas de integración | Variable de entorno de usuario de Windows | Fijo en el CI: contenedor `postgres:17` desechable | INF-005 |
| `ConnectionStrings:Sitio` | admin-api | `dotnet user-secrets` | Configuración del hosting del admin (DEP-004) | DB-001 |
| `NUXT_DATABASE_URL` | public-web (rol público) | `public-web/.dev.vars` | Secreto de Cloudflare Pages (DEP-003) | DB-003, PUB-001 |
| `Storage:R2:*` (AccountId, AccessKeyId, SecretAccessKey) | admin-api (subir imágenes) | No aplica: carpeta local del disco | User-secrets → hosting del admin | INF-013, API-015 |
| `NUXT_PUBLIC_TURNSTILE_SITE_KEY` | public-web (navegador, **no es secreto**) | Llave de prueba pública de Cloudflare | Configuración de Pages | INT-006 |
| `NUXT_TURNSTILE_SECRET_KEY` | public-web (servidor) | Llave de prueba pública de Cloudflare | Secreto de Cloudflare Pages | INT-006 |
| `NUXT_MERCADOPAGO_ACCESS_TOKEN` | public-web (crear preferencia, consultar pago) | Token de la cuenta de pruebas (`TEST-…`) | Secreto de Pages (`APP_USR-…`) | INT-001, DEP-007 |
| `NUXT_MERCADOPAGO_WEBHOOK_SECRET` | public-web (validar firma del webhook) | Secreto de la cuenta de pruebas | Secreto de Cloudflare Pages | INT-003 |
| `Notificaciones:Telegram:*` (BotToken, ChatId) | Notificación de pedidos | User-secrets | Configuración del hosting | INT-008 |

Los nombres de las filas marcadas con su tarea futura son la **propuesta**; si la tarea los cambia, debe actualizar esta tabla y las plantillas.

## Cómo configurar en local

```powershell
# admin-api
dotnet user-secrets set "ConnectionStrings:Sitio" "Host=localhost;Port=5444;Database=shopping_produccion;Username=shopping_produc;Password=..." --project backend/src/Sitio.AdminApi
dotnet user-secrets list --project backend/src/Sitio.AdminApi

# pruebas de integración (variable de usuario; abre una terminal nueva después)
[Environment]::SetEnvironmentVariable('SITIO_TEST_DB', 'Host=localhost;Port=5444;Database=shopping_produccion;Username=shopping_produc;Password=...', 'User')

# public-web
Copy-Item public-web/.dev.vars.example public-web/.dev.vars   # y llena los valores
```

Los user-secrets se guardan fuera del repositorio, en `%APPDATA%\Microsoft\UserSecrets\8a0d7da1-ef4f-449a-8941-a470bd5073ce\secrets.json`.

## Escaneo con gitleaks

- **CI:** el workflow `.github/workflows/secrets.yml` (check `gitleaks`) corre en todos los PR y en `main`.
  - Usa el binario oficial con versión y checksum fijos.
  - Antes de escanear se autoprueba: genera una llave AWS falsa fuera del repo y exige que se detecte.
  - Revisa el historial completo, no solo el último commit. Un secreto que se sube y se borra en el siguiente commit **sigue expuesto**.
- **Reglas:** `.gitleaks.toml` usa las reglas de fábrica de gitleaks más las propias del proyecto:
  - contraseñas en cadenas de conexión de Npgsql y en URIs `postgres://`;
  - tokens de Mercado Pago;
  - la llave secreta de Turnstile.
- **En local, antes de hacer push** (opcional), con el binario de [gitleaks](https://github.com/gitleaks/gitleaks/releases):

  ```powershell
  gitleaks git --config .gitleaks.toml --redact -v .
  ```

### Falso positivo

Si el hallazgo es un valor de prueba o un marcador de documentación, agrégalo a la lista permitida de su regla en `.gitleaks.toml` y explica por qué en un comentario. Si es un secreto real, **no lo agregues**: sigue el procedimiento de la siguiente sección.

## Si se filtra un secreto

1. **Rótalo de inmediato** en el servicio de origen (Supabase, Cloudflare, Mercado Pago, Telegram) y actualiza el valor donde vive. Borrar el commit **no basta**: el valor ya pudo copiarse.
2. Revisa los accesos del servicio desde la fecha del commit.
3. Limpia el historial solo después de rotar; la limpieza no reemplaza la rotación.
4. Registra el incidente: qué se filtró, cuándo, quién lo rotó y cuándo.
