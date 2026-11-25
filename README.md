# Sitio web administrable (Vue + TypeScript + ASP.NET + PostgreSQL)

Proyecto de dos aplicaciones web:

1. **Administración:** para cargar y editar el contenido. Vue + TypeScript, API ASP.NET Core y PostgreSQL. Puede correr en local.
2. **Sitio público:** solo consulta. Vue + TypeScript, en hosting. Muestra lo que se cargó en la administración.

El contenido inicial es una **página de inicio** con imagen principal, título y objetivo, más **N secciones** de imágenes con leyenda que se pueden agregar, editar, reordenar y eliminar, y un **footer** administrable.

Además, una **tienda en línea** sin cuentas de cliente: catálogo con buscador, carrito, pedidos para recoger en mostrador o a domicilio, y pago con tarjeta (Mercado Pago), efectivo o SPEI. Los pedidos se gestionan desde el admin.

## Estructura del repositorio

```text
sitio-administrable/
├── backend/          ← API de administración (ASP.NET Core 10) y pruebas
├── admin-web/        ← Admin (Vue 3 + TS + PrimeVue)
├── public-web/       ← Sitio público (Nuxt SSR, Cloudflare Pages)
├── packages/tema/    ← @sitio/tema: genera los colores del negocio con contraste AA (lo usan admin y sitio)
├── db/               ← setup-local.sql y extensions.sql (PostgreSQL local y CI)
├── .github/workflows/ ← CI: backend.yml, admin-web.yml, public-web.yml, tema.yml, secrets.yml (gitleaks)
├── docs/             ← Documentación técnica, ADR e inventario de secretos (docs/secretos)
├── task/             ← Plan de tareas atómicas (empieza por task/README.md)
├── 01…07-*.md        ← Requerimientos y decisiones
```

## Desarrollo local

Requisitos: .NET SDK 10, Node.js LTS y el PostgreSQL local (EDB Advanced Server 11, puerto 5444, base `shopping_produccion`). Ver la decisión D-50.

```bash
# 1. Preparar la base (una sola vez, como superusuario): modo PostgreSQL estándar,
#    extensiones unaccent/pg_trgm/pgcrypto y permiso CREATEROLE
psql -h localhost -p 5444 -U enterprisedb -d shopping_produccion -f db/setup-local.sql

# 2. Cadena de conexión para las pruebas, como variable de entorno de tu usuario
#    (formato en .env.example; nunca en el repositorio)
setx SITIO_TEST_DB "Host=localhost;Port=5444;Database=shopping_produccion;Username=shopping_produc;Password=..."

# 3. Backend (la API lee su cadena de conexión de user-secrets; ver backend/README.md)
cd backend
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:Sitio" "Host=localhost;Port=5444;Database=shopping_produccion;Username=shopping_produc;Password=..." --project src/Sitio.AdminApi
dotnet ef database update --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi
dotnet build
dotnet test --filter "Category!=Integration"   # sin base de datos
dotnet test                                    # todo (usa SITIO_TEST_DB)

# 4. Frontends (cada uno en su carpeta)
cd ../admin-web  && npm install && npm run dev   # http://localhost:5173
cd ../public-web && npm install && npm run dev   # http://localhost:3000
```

Antes de un PR, en cada frontend: `npm run lint`, `npm run typecheck`, `npm test` y `npm run build`. Detalles en [admin-web](admin-web/README.md), [public-web](public-web/README.md) y [backend](backend/README.md) (incluye el CI).

Cómo trabajar con ramas, commits y PR: [CONTRIBUTING.md](CONTRIBUTING.md).

**Secretos:** ningún valor real va al repositorio; el check `gitleaks` bloquea el PR que lo intente. Qué secretos existen, dónde vive cada uno y qué hacer si se filtra: [docs/secretos](docs/secretos/README.md).

## Documentos

| # | Documento | Contenido |
|---|---|---|
| 01 | [Requerimientos iniciales](01-requerimientos-iniciales.md) | Alcance, actores, arquitectura propuesta, requerimientos funcionales y no funcionales, reglas de negocio, modelo de datos inicial, endpoints, flujos y preguntas abiertas |
| 02 | [Registro de decisiones](02-decisiones.md) | Qué se decidió, qué se descartó y por qué |
| 03 | [Tienda en línea](03-tienda-en-linea.md) | Menú, catálogo con buscador, carrito, compra sin cuenta, pagos con Mercado Pago / efectivo / SPEI, inventario con apartado, entregas por zona y gestión de pedidos en el admin |
| 04 | [Catálogos: empresa, sucursales y almacenes](04-catalogos-empresa-sucursales.md) | Datos fiscales de la empresa (RFC, régimen fiscal, régimen capital, uso CFDI), sucursales con encargado y almacén principal A01 obligatorio |
| 05 | [Catálogo de clientes y tipos de venta](05-catalogo-clientes.md) | Clientes ligados a nombre y teléfono, datos fiscales para CFDI 4.0, cliente genérico (público en general), domicilio fiscal, contactos y tipo de venta (contado hoy, crédito después) |
| 06 | [Catálogo de productos y categorías](06-catalogo-productos.md) | Alta rápida con imagen y nombre (borrador), publicación al completar, SKU automático, código de barras opcional, datos SAT sugeridos por categoría |
| 07 | [Requerimientos cerrados y recomendaciones](07-requerimientos-cerrados.md) | Consolidación funcional, UX, arquitectura y BD; propuestas cerradas para comenzar implementación |

> **Fuente de implementación:** el documento `07-requerimientos-cerrados.md` consolida las recomendaciones aprobadas en esta revisión. Las decisiones nuevas o contradictorias deben registrarse en `02-decisiones.md` antes de cambiarlo.

## Relación con otras guías

- [Guía de tecnologías y hosting](../guia-tecnologias-y-hosting.md): dónde publicar el sitio público, la API y la base de datos.
- [Estudio multimedia](../estudio-multimedia-gratis-claude-code.md): cómo optimizar las imágenes antes de subirlas.
- [Identidad de marca](../identidad-de-marca.md): colores y tipografías del sitio público.
