# Docker local (stack completo)

Stack de **desarrollo** con PostgreSQL, la API de administración, el admin, el sitio público y un servidor de imágenes con TLS local. No hace falta instalar .NET, Node ni PostgreSQL en la máquina: solo Docker Engine con el plugin Compose.

> No reemplaza el despliegue de producción: el sitio público se publica en Cloudflare Pages y la API/admin en App Service o equivalente (tareas [DEP-003](../task/09-Despliegue/DEP-003.md) a [DEP-005](../task/09-Despliegue/DEP-005.md)). Aquí todo corre por HTTP en `localhost`, salvo el servidor de imágenes.

## 1. Configurar

```bash
cp .env.example .env
```

Completa en `.env` **sin subirlo al repositorio**:

| Variable | Para qué |
|---|---|
| `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB` | Superusuario de postgres:17; aplica las migraciones (necesita `CREATEROLE`) |
| `SITIO_DB_PASSWORD` | Contraseña del usuario `sitio_admin_api` (miembro de `rol_admin_api`) |
| `SITIO_PUBLIC_DB_PASSWORD` | Contraseña del usuario `sitio_public` (miembro de `rol_public`) |
| `SITIO_ADMIN_EMAIL`, `SITIO_ADMIN_NAME`, `SITIO_ADMIN_PASSWORD` | Primer Administrador (opcional, paso 4) |
| `IMAGES_ORIGIN` | Origen https de las imágenes; por defecto `https://localhost:8443` |
| `NOMBRE_COMERCIAL` | Texto del encabezado mientras no haya logo |

Las contraseñas de `SITIO_PUBLIC_DB_PASSWORD` van dentro de una URL (`NUXT_DATABASE_URL`): usa solo letras, números y guiones, o codifícalas con percent-encoding. El check `gitleaks` bloquea valores reales en el repositorio.

Puertos (se pueden cambiar en `.env`):

| Servicio | URL | Variable |
|---|---|---|
| Admin | http://localhost:5173 | `ADMIN_PORT` |
| AdminApi | http://localhost:5265 | `API_PORT` |
| Sitio público | http://localhost:3000 | `PUBLIC_PORT` |
| PostgreSQL | localhost:5432 | `DB_PORT` |
| Imágenes | https://localhost:8443 | `IMAGES_PORT` |

## 2. Primera vez: base de datos

Las migraciones **no** se aplican automáticamente. El stack se levanta primero solo con la BD, se migran el esquema y los roles, y después se crean los usuarios LOGIN de las aplicaciones.

```bash
docker compose up -d db
docker compose --profile setup run --rm --build migrate
docker compose --profile setup run --rm db-roles
```

- `db` aplica `db/extensions.sql` en el `initdb` (`unaccent`, `pg_trgm`, `pgcrypto`). No se usa `db/setup-local.sql` porque contiene comandos propios de EDB.
- `migrate` ejecuta `dotnet ef database update` con el superusuario. La migración `RolesBd` crea `rol_admin_api`, `rol_public` y `rol_cron`.
- `db-roles` ejecuta `db/docker-usuarios-app.sql`: crea o actualiza `sitio_admin_api` y `sitio_public` y les da membresía en esos grupos. Es idempotente.

Si la BD ya tenía datos de una corrida anterior, estos dos comandos se pueden volver a ejecutar sin duplicar nada.

## 3. Levantar las aplicaciones

```bash
docker compose up -d --build
```

`admin-web` hornea `VITE_IMAGENES_ORIGEN` en el bundle: si cambias `IMAGES_ORIGIN`, vuelve a construir esa imagen (`docker compose up -d --build admin-web`). `public-web` lee `NUXT_PUBLIC_IMAGES_ORIGIN` en runtime, así que basta con reiniciarlo.

### Confianza del certificado de imágenes

La API guarda las variantes WebP en el volumen `admin-storage` y Caddy las sirve en `https://localhost:8443`. El sitio público solo acepta orígenes `https` en su CSP, por lo que el navegador debe confiar en la CA interna de Caddy. Es un paso único:

```bash
docker compose cp images:/data/caddy/pki/authorities/local/root.crt ./caddy-local-root.crt
```

- **Windows (navegador en el host):** importa el `.crt` en *Trusted Root Certification Authorities* del usuario:

  ```powershell
  certutil -addstore -user Root .\caddy-local-root.crt
  ```

- **Linux / WSL (navegador en Linux):**

  ```bash
  sudo cp caddy-local-root.crt /usr/local/share/ca-certificates/sitio-docker-caddy.crt
  sudo update-ca-certificates
  ```

Reinicia el navegador después de importarlo. Sin este paso el resto del stack funciona, pero las fotos no cargan (la CSP las bloquea). El `.crt` está ignorado por git.

## 4. Primer Administrador (opcional)

La API exige sesión para `/api/admin/*`. Para crear el primer usuario con la CLI existente:

```bash
docker compose --profile setup run --rm admin-seed
```

La contraseña se toma de `SITIO_ADMIN_PASSWORD` y es temporal: al entrar se pide cambiarla. Si ya hay un Administrador, el comando no hace cambios.

## 5. Comprobación

```bash
curl http://localhost:5265/health              # {"status":"Healthy",...}
curl -i http://localhost:5265/api/admin/home   # 401: todo /api/admin exige sesión
curl http://localhost:3000/api/health          # {"status":"ok"}
curl -k https://localhost:8443/                # Caddy responde (404 si aún no hay archivos)
```

En el navegador:

- http://localhost:5173 → menú del admin; las pantallas que leen la API piden sesión.
- http://localhost:3000 → sitio público con el tema y el catálogo que haya en la BD.
- Tras subir una imagen desde el admin, `https://localhost:8443/<clave>/800.webp` debe cargar sin error de certificado.

## Operación

```bash
docker compose logs -f admin-api public-web
docker compose restart public-web
docker compose down          # conserva los volúmenes
docker compose down -v       # borra BD, imágenes y certificados: vuelve al paso 2
```

Para aplicar migraciones nuevas (por ejemplo después de actualizar `main`):

```bash
docker compose up -d db
docker compose --profile setup run --rm --build migrate
docker compose --profile setup run --rm db-roles   # solo si cambiaron los roles
docker compose up -d --build
```

## Notas

- La API corre con `ASPNETCORE_ENVIRONMENT=Development` dentro del contenedor: así no emite HSTS ni intenta redirigir a HTTPS sobre HTTP. La cookie es `Secure`, lo cual los navegadores aceptan en `http://localhost`; **no accedas por IP de LAN**. Para acceso LAN haría falta terminar TLS también para la API/admin.
- `admin-web` usa nginx con `try_files` para Vue Router y un proxy `/api/` (incluye `client_max_body_size: 60m` para la importación de ZIP de imágenes).
- `public-web` se compila con `NITRO_PRESET=node-server`; en Cloudflare se compila con el preset `cloudflare_pages`. No se pasan secretos durante el build: `NUXT_DATABASE_URL` se inyecta solo en runtime.
