# 01 — Requerimientos iniciales

**Proyecto:** sitio web administrable (versión 1)
**Estado:** borrador en definición (ver [02-decisiones.md](02-decisiones.md))
**Stack definido:** Vue 3 + TypeScript (admin) · Nuxt (sitio público) · ASP.NET Core (.NET 10) · PostgreSQL

---

## Índice

1. [Objetivo y alcance](#1-objetivo-y-alcance)
2. [Actores](#2-actores)
3. [Decisión clave: cómo llega el contenido del admin local al sitio en hosting](#3-decisión-clave-cómo-llega-el-contenido-al-hosting)
4. [Arquitectura propuesta](#4-arquitectura-propuesta)
5. [Requerimientos funcionales: administración](#5-requerimientos-funcionales-administración)
6. [Requerimientos funcionales: sitio público](#6-requerimientos-funcionales-sitio-público)
7. [Reglas de negocio](#7-reglas-de-negocio)
8. [Requerimientos no funcionales](#8-requerimientos-no-funcionales)
9. [Modelo de datos inicial](#9-modelo-de-datos-inicial)
10. [Endpoints de la API (borrador)](#10-endpoints-de-la-api-borrador)
11. [Flujos principales](#11-flujos-principales)
12. [Historias de usuario con criterios de aceptación](#12-historias-de-usuario)
13. [Fuera de alcance en la versión 1](#13-fuera-de-alcance-en-la-versión-1)
14. [Preguntas abiertas](#14-preguntas-abiertas)

---

## 1. Objetivo y alcance

**Objetivo:** que una persona sin conocimientos técnicos pueda cambiar el contenido del sitio (imagen principal, título, objetivo y secciones) **sin tocar código ni volver a publicar el sitio**.

| Aplicación | Para quién | Qué hace | Dónde corre |
|---|---|---|---|
| **Admin** (`admin-web` + `admin-api`) | Administrador del contenido | Crear, editar, reordenar y eliminar contenido | Local (PC del administrador) o en hosting con acceso restringido |
| **Sitio público** (`public-web` + `public-api`) | Visitantes | Solo **consultar** y mostrar el contenido | Hosting (internet) |

**Contenido de la versión 1:**

| Bloque | Elementos | Cantidad |
|---|---|---|
| **Inicio (Home)** | Imagen principal, título y objetivo | 1 (único) |
| **Secciones** | Título, texto descriptivo y una o varias imágenes, cada una con su leyenda | 0 a N, en el orden que defina el admin |
| **Footer** | Logo, frase, contacto, redes sociales, WhatsApp, horario, copyright y aviso de privacidad (campos fijos) | 1 (único), visible en todo el sitio |

---

## 2. Actores

| Actor | Descripción | Permisos |
|---|---|---|
| **Administrador** | Persona que gestiona el contenido. **Puede haber varios, todos con los mismos permisos** (D-11) | Todo en la app de administración, incluida la gestión de otros administradores |
| **Visitante** | Cualquier persona en internet | Solo lectura del sitio público; no inicia sesión |
| **Sistema** | Procesos automáticos | Optimizar imágenes, invalidar caché |

> ✅ Decidido (D-11): **varios administradores con un solo rol**. Los roles distintos (por ejemplo, un editor que no puede eliminar) quedan fuera de la versión 1.

---

## 3. Decisión clave: cómo llega el contenido al hosting

Si el admin corre **en local** y el sitio público en **hosting**, el sitio público **no puede leer una base de datos ni imágenes que viven en tu PC**. Tu PC no siempre está encendida, no tiene IP fija y exponerla a internet es un riesgo. Hay que elegir una de estas opciones:

| Opción | Cómo funciona | A favor | En contra |
|---|---|---|---|
| **A. BD e imágenes en la nube; admin local** ⭐ | La app de admin corre en tu PC, pero se conecta a un **PostgreSQL en la nube** y sube las imágenes a un **almacenamiento en la nube**. El sitio público lee de ahí a través de su API | Cumple "admin local + público conectado a la BD". Los cambios se ven al instante. Hay una sola fuente de verdad | Necesitas BD e imágenes en la nube (hay opciones gratis o de pocos dólares) |
| **B. Todo local + botón "Publicar"** | BD e imágenes en tu PC. Un botón **exporta** el contenido (JSON + imágenes) y lo sube al hosting como sitio estático | Lo más barato y seguro: el sitio público no tiene BD ni API | Los cambios se ven hasta que publicas. El sitio público **no** se conecta a la BD |
| **C. Todo en hosting** | Admin, API, BD e imágenes en la nube; el admin se protege con login | Administrar desde cualquier lugar | Exponer el admin a internet exige más seguridad |

**✅ Decidido (D-01): Opción A.** Cumple lo pedido y permite pasar a la **Opción C** más adelante sin cambiar código: solo se despliega el admin en el hosting.

**Regla importante:** el navegador **nunca** se conecta directo a PostgreSQL. El sitio público (Vue) siempre lee mediante una **API de solo lectura**.

---

## 4. Arquitectura propuesta

```mermaid
flowchart LR
    subgraph Local[PC del administrador]
        AW[admin-web<br/>Vue 3 + TS] --> AA[admin-api<br/>ASP.NET Core<br/>lectura + escritura]
    end

    subgraph Nube[Hosting / nube]
        DB[(PostgreSQL<br/>Supabase)]
        ST[Imágenes<br/>Cloudflare R2 + CDN]
        PW[public-web<br/>Nuxt SSR en Cloudflare<br/>/server/api = SOLO lectura + caché]
    end

    AA -- usuario BD con escritura --> DB
    AA -- sube imágenes --> ST
    PW -- usuario BD solo SELECT<br/>vía pooler de Supabase --> DB
    V[Visitante] --> PW
    V -- imágenes vía CDN --> ST
```

### Estructura de la solución

```text
sitio-administrable/
├── backend/
│   ├── SitioAdmin.sln
│   ├── src/
│   │   ├── Sitio.Domain/          ← entidades y reglas (SiteSettings, Section, SectionImage)
│   │   ├── Sitio.Application/     ← casos de uso, DTOs, validaciones (FluentValidation)
│   │   ├── Sitio.Infrastructure/  ← EF Core + Npgsql, subida a Cloudflare R2 (API compatible con S3)
│   │   └── Sitio.AdminApi/        ← API de administración (escritura, con login)
│   └── tests/
├── admin-web/                     ← Vue 3 + TS + Vite + Pinia + Vue Router
└── public-web/                    ← Nuxt (Vue 3 + TS) con SSR
    └── server/api/page.get.ts     ← única ruta de lectura (SELECT a Supabase, con caché)
```

**Separación de responsabilidades (D-05):**

- **ASP.NET** solo existe en el admin. Es el **único** que escribe en la BD y en R2, y aplica todas las reglas de negocio.
- **Nuxt** lee la BD desde su servidor con un usuario de **solo SELECT**. **No tiene** ninguna ruta de escritura: aunque alguien lo atacara, no podría modificar el contenido.
- Así **no hay una segunda API .NET que hospedar**: el sitio público entero corre en Cloudflare, en su plan gratis.
- **Contrato compartido:** las vistas y columnas que Nuxt lee se documentan como contrato. Un cambio en las migraciones de EF Core que lo rompa debe actualizar también `page.get.ts`. Para reducir ese riesgo, Nuxt lee una **vista de PostgreSQL** (`v_public_page`) en lugar de las tablas directamente.

### Tecnologías

| Capa | Tecnología | Nota |
|---|---|---|
| Frontend admin | **Vue 3 + TypeScript + Vite**, Pinia, Vue Router, una librería de UI (PrimeVue o Vuetify) | Formularios, tablas y arrastrar para reordenar |
| Frontend público | **Nuxt** (Vue 3 + TypeScript) con SSR, desplegado en **Cloudflare** (Pages/Workers) | Decidido (D-03): el SEO importa y Nuxt genera el HTML en el servidor |
| Lectura pública | **Rutas de servidor de Nuxt** (`/server/api`) + `postgres` (postgres.js) | Decidido (D-05). Se conecta por el **pooler de Supabase** (modo transacción), adecuado para entornos serverless |
| Backend (admin) | **ASP.NET Core 10**, Minimal APIs o Controllers | Solo para el admin |
| Acceso a datos (admin) | **EF Core + Npgsql**, migraciones | Las migraciones de EF Core son la **única** fuente del esquema |
| Base de datos | **PostgreSQL en Supabase** (plan gratis) | Decidido (D-06). En desarrollo, PostgreSQL en Docker. Solo se usa la base de datos; la autenticación y la API automática de Supabase no se usan |
| Imágenes | **Cloudflare R2** + dominio propio (ej. `img.tusitio.com`) | Decidido (D-07). En la BD solo se guarda la **clave** del archivo. Desde .NET se sube con el SDK de AWS S3 (R2 es compatible) |
| Procesamiento de imágenes | **SixLabors.ImageSharp** o **SkiaSharp** | Redimensionar y convertir a WebP al subir. Revisa la licencia de ImageSharp para uso comercial |
| Autenticación admin | **ASP.NET Core Identity** con cookie | |

---

## 5. Requerimientos funcionales: administración

### 5.1 Acceso

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-A01 | El administrador inicia sesión con usuario y contraseña | Alta |
| RF-A02 | El administrador cierra sesión | Alta |
| RF-A03 | La sesión expira tras 30 minutos de inactividad (configurable) | Media |
| RF-A04 | Toda pantalla del admin, excepto el login, exige sesión activa | Alta |

> Aunque el admin corra en local, **se requiere login**. La API de admin escribe en una BD en la nube y no debe quedar abierta.

### 5.2 Inicio (Home)

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-H01 | Ver el contenido actual del Home: imagen, título y objetivo | Alta |
| RF-H02 | **Subir o reemplazar la imagen principal** (hero) | Alta |
| RF-H03 | Capturar el **texto alternativo** (`alt`) de la imagen principal | Alta |
| RF-H04 | Editar el **título** | Alta |
| RF-H05 | Editar el **objetivo** (texto de varias líneas) | Alta |
| RF-H06 | Ver una **vista previa** antes de guardar | Media |
| RF-H07 | Al guardar, mostrar confirmación o los errores de validación por campo | Alta |

### 5.3 Secciones

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-S01 | Listar las secciones en su orden de aparición, con miniatura, título, número de imágenes y estado (visible/oculta) | Alta |
| RF-S02 | **Crear** una sección nueva. No hay límite fijo (de 0 a N) | Alta |
| RF-S03 | **Editar** el título y el **texto descriptivo** de la sección | Alta |
| RF-S04 | **Eliminar** una sección, con confirmación ("¿Eliminar la sección X y sus N imágenes?") | Alta |
| RF-S05 | **Reordenar** secciones (arrastrar y soltar, o botones subir/bajar) | Alta |
| RF-S06 | **Ocultar o mostrar** una sección sin eliminarla | Media |
| RF-S06b | **Elegir el diseño** de cada sección: **cuadrícula**, **carrusel** o **imagen + texto alternado** (D-08) | Alta |
| RF-S07 | **Agregar imágenes** a una sección, una o varias a la vez | Alta |
| RF-S08 | Capturar o editar la **leyenda** de cada imagen | Alta |
| RF-S09 | Capturar o editar el **texto alternativo** de cada imagen | Alta |
| RF-S10 | **Reemplazar** el archivo de una imagen conservando su leyenda | Media |
| RF-S11 | **Eliminar** una imagen de la sección, con confirmación | Alta |
| RF-S12 | **Reordenar** las imágenes dentro de una sección | Media |

### 5.4 Footer (D-09, D-10)

El footer tiene **campos fijos**: el admin los llena o los deja vacíos, y **lo que queda vacío no se muestra** en el sitio público.

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-F01 | Ver y editar el footer en una sola pantalla, con vista previa | Alta |
| RF-F02 | **Logo del footer:** subir o reemplazar (PNG/SVG/WebP con fondo transparente) y su texto alternativo | Media |
| RF-F03 | **Frase corta** debajo del logo | Baja |
| RF-F04 | **Contacto:** teléfono, correo y dirección. Opcional: enlace de Google Maps | Alta |
| RF-F05 | **Redes sociales:** agregar, editar, eliminar, reordenar y ocultar redes (Facebook, Instagram, TikTok, YouTube, LinkedIn, X u otra), cada una con su URL | Alta |
| RF-F06 | **WhatsApp:** número y mensaje predefinido. En el sitio genera un enlace `https://wa.me/<número>?text=<mensaje>` | Alta |
| RF-F07 | **Horario de atención:** texto libre corto (por ejemplo, "Lun–Vie 9:00–18:00 · Sáb 10:00–14:00") | Media |
| RF-F08 | **Copyright:** nombre que aparece en "© {año} {nombre}". El año lo pone el sistema automáticamente | Media |
| RF-F09 | **Aviso de privacidad:** texto editable que se publica en la página `/aviso-de-privacidad`, enlazada desde el footer | Alta |

### 5.5 Administradores (D-11)

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-U01 | Listar administradores: nombre, correo, estado (activo/inactivo) y último acceso | Alta |
| RF-U02 | **Crear** un administrador con nombre, correo y contraseña temporal | Alta |
| RF-U03 | Al primer inicio de sesión con contraseña temporal, el sistema **obliga a cambiarla** | Alta |
| RF-U04 | **Desactivar o reactivar** un administrador. No se eliminan, para conservar el historial de quién hizo cada cambio | Alta |
| RF-U05 | Restablecer la contraseña de otro administrador (genera una nueva contraseña temporal) | Media |
| RF-U06 | Cada administrador puede cambiar su propia contraseña | Alta |
| RF-U07 | En cada registro de contenido se muestra **quién y cuándo** lo modificó por última vez | Media |
| RF-U08 | Al crear el sistema se genera el **primer administrador** por un comando de instalación, no desde una pantalla pública | Alta |

### 5.6 Imágenes (comportamiento del sistema)

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-I01 | Validar formato y tamaño **antes** de subir (en el navegador) y **otra vez en la API** | Alta |
| RF-I02 | Generar automáticamente versiones optimizadas (WebP en 400, 800 y 1600 px de ancho) | Media |
| RF-I03 | Eliminar los metadatos de la imagen (EXIF, ubicación GPS) | Alta |
| RF-I04 | Al eliminar o reemplazar una imagen, borrar sus archivos del almacenamiento | Media |
| RF-I05 | Mostrar el progreso de subida | Baja |

---

## 6. Requerimientos funcionales: sitio público

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-P01 | Mostrar el Home: imagen principal a todo el ancho, título y objetivo | Alta |
| RF-P02 | Mostrar debajo las **secciones visibles**, en el orden definido por el admin | Alta |
| RF-P03 | Cada sección muestra su título, su texto descriptivo y sus imágenes con su leyenda, **con el diseño elegido** (cuadrícula, carrusel o alternado) | Alta |
| RF-P04 | Las imágenes cargan en el tamaño adecuado según la pantalla (`srcset`) y con carga diferida, excepto el hero | Alta |
| RF-P05 | Al tocar una imagen, se abre en grande (lightbox) con su leyenda | Baja |
| RF-P05b | Mostrar el **footer** al final de todas las páginas, solo con los campos que tengan valor. Teléfono como enlace `tel:`, correo como `mailto:`, WhatsApp como `wa.me`, y redes con su icono, en el orden definido | Alta |
| RF-P05c | Mostrar la página `/aviso-de-privacidad` con el texto capturado en el admin | Alta |
| RF-P05d | Incluir los datos de contacto como **datos estructurados** (`LocalBusiness` en JSON-LD) para SEO local | Media |
| RF-P06 | Si la API no responde, mostrar un mensaje amable y no una pantalla en blanco | Alta |
| RF-P07 | El sitio público **no tiene** ninguna opción de edición ni de inicio de sesión | Alta |
| RF-P08 | Los cambios guardados en el admin se reflejan en el sitio público en un máximo de **5 minutos** (por la caché) | Media |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | Existe **un solo** registro de configuración del Home. No se crea ni se elimina; solo se edita |
| RN-02 | El título del Home es obligatorio, de 3 a 120 caracteres |
| RN-03 | El objetivo del Home es obligatorio, de 10 a 1000 caracteres |
| RN-04 | La imagen principal es obligatoria para que el Home se considere completo. Mientras no exista, el sitio público muestra un fondo de color de marca |
| RN-05 | Formatos permitidos: **JPG, PNG y WebP**. Se valida el contenido real del archivo, no solo la extensión |
| RN-06 | Tamaño máximo por imagen al subir: **5 MB** |
| RN-07 | Dimensiones mínimas: hero 1600 px de ancho; imágenes de sección 800 px |
| RN-08 | El texto alternativo es obligatorio en todas las imágenes, de 5 a 150 caracteres (accesibilidad y SEO) |
| RN-09 | La leyenda es opcional, con un máximo de 300 caracteres |
| RN-10 | El título de una sección es opcional, con un máximo de 120 caracteres. El texto descriptivo es opcional, con un máximo de 2000 caracteres |
| RN-11 | Una sección **visible** debe tener al menos 1 imagen. Una sección sin imágenes solo puede guardarse como **oculta** |
| RN-12 | El orden de las secciones es único y consecutivo (1, 2, 3…). Al eliminar o mover una sección, se reordena el resto automáticamente |
| RN-13 | Al eliminar una sección se eliminan también sus imágenes (BD y almacenamiento) |
| RN-14 | Límite práctico sugerido: **50 secciones** y **30 imágenes por sección**. Es configurable y evita páginas demasiado pesadas |
| RN-15 | Todo registro guarda fecha de creación, fecha de última modificación y quién lo modificó |
| RN-16 | El diseño de una sección es obligatorio y solo puede ser `grid`, `carousel` o `alternating`. Valor por defecto: `grid` |
| RN-17 | Existe **un solo** registro de footer; solo se edita. Todos sus campos son opcionales y lo vacío no se muestra |
| RN-18 | Teléfono: 10 dígitos (México); se guarda solo con números y se muestra con formato (`477 123 4567`) |
| RN-19 | WhatsApp: código de país + número, solo dígitos (por ejemplo, `524771234567`). Mensaje predefinido de máximo 200 caracteres |
| RN-20 | Correo con formato válido. Dirección de máximo 200 caracteres. Horario de máximo 200. Frase de máximo 160 |
| RN-21 | Toda URL (redes, Google Maps) debe empezar con `https://`. El sistema avisa si la URL no corresponde a la red elegida (por ejemplo, Instagram con un enlace de Facebook) |
| RN-22 | Máximo **10 redes sociales**. No se repite la misma red, salvo "Otra" |
| RN-23 | El año del copyright siempre es el **año actual**; no se captura |
| RN-24 | Si el aviso de privacidad está vacío, el enlace no aparece en el footer. Se recomienda **no dejarlo vacío**: el sitio muestra datos de contacto y WhatsApp, y en México la LFPDPPP exige aviso de privacidad cuando se recaban datos personales |
| RN-25 | El correo de cada administrador es **único** y es su usuario para iniciar sesión |
| RN-26 | Siempre debe existir **al menos un administrador activo**. Nadie puede desactivarse a sí mismo |
| RN-27 | Los administradores no se eliminan, solo se desactivan. Un administrador desactivado no puede iniciar sesión y sus sesiones abiertas se cierran |
| RN-28 | Contraseña de al menos 10 caracteres, con letras y números |

---

## 8. Requerimientos no funcionales

| ID | Categoría | Requerimiento |
|---|---|---|
| RNF-01 | Rendimiento | El sitio público carga el contenido inicial (LCP) en **menos de 2.5 s** en 4G. Lighthouse ≥ 90 en rendimiento |
| RNF-02 | Rendimiento | La ruta de lectura de Nuxt responde en **menos de 300 ms** (con caché) |
| RNF-03 | Caché | Nuxt cachea el contenido hasta 5 minutos (`routeRules` con `swr` o `defineCachedEventHandler`). Las imágenes se sirven desde R2 por CDN con caché larga, usando nombres únicos por versión |
| RNF-04 | Seguridad | HTTPS obligatorio en todo lo que esté en la nube |
| RNF-05 | Seguridad | Nuxt usa un rol de BD con **solo SELECT** sobre la vista pública. La API de admin usa otro rol con permisos de escritura sobre las tablas del contenido únicamente. Ninguno usa el usuario `postgres` ni la `service_role` de Supabase |
| RNF-06 | Seguridad | Contraseñas con hash (ASP.NET Identity). Bloqueo tras 5 intentos fallidos de inicio de sesión |
| RNF-07 | Seguridad | CORS: la API de admin solo acepta el origen del admin. La ruta de lectura de Nuxt no necesita CORS (la consume el propio Nuxt) |
| RNF-08 | Seguridad | Rate limiting en el login del admin y una regla de Cloudflare para la ruta pública (por ejemplo, 60 peticiones/minuto por IP) |
| RNF-09 | Seguridad | Cadenas de conexión y llaves de almacenamiento fuera del código (User Secrets en local; variables de entorno o Key Vault en la nube) |
| RNF-10 | Seguridad | Las imágenes subidas se validan por contenido y se vuelven a codificar (se elimina cualquier contenido oculto) |
| RNF-11 | Accesibilidad | Sitio público conforme a WCAG 2.1 AA: `alt` obligatorio, contraste, navegación con teclado |
| RNF-12 | SEO | Título y descripción (meta) del sitio tomados del Home; imagen Open Graph = hero |
| RNF-13 | Responsivo | Admin y sitio público usables desde 360 px de ancho (celular) |
| RNF-14 | Disponibilidad | El sitio público debe seguir funcionando aunque la PC del administrador esté apagada |
| RNF-15 | Respaldos | El plan gratis de Supabase **no garantiza respaldos descargables**. Se requiere un `pg_dump` diario automático (GitHub Actions o tarea programada) guardado en R2, con 7 días de retención. Las imágenes ya están en R2 con redundancia |
| RNF-15b | Disponibilidad | **Evitar la pausa de Supabase:** el plan gratis pausa el proyecto tras ~7 días sin actividad. Un **Cron Trigger de Cloudflare** (o GitHub Actions) ejecuta una consulta ligera al menos una vez al día. Si el sitio crece, pasar a Supabase Pro (~$25/mes) |
| RNF-16 | Mantenibilidad | Migraciones de BD con EF Core; pruebas unitarias en reglas de negocio |
| RNF-17 | Costo | Operación mensual objetivo de la versión 1: **$0–15 USD** (ver la [guía de hosting](../guia-tecnologias-y-hosting.md)) |

---

## 9. Modelo de datos inicial

```mermaid
erDiagram
    SITE_SETTINGS {
        int id PK "siempre 1"
        varchar title "3-120"
        text objective "10-1000"
        varchar hero_image_key "ruta en almacenamiento"
        varchar hero_image_alt "5-150"
        timestamptz updated_at
        varchar updated_by
    }
    SECTION {
        uuid id PK
        varchar title "opcional, máx. 120"
        text description "opcional, máx. 2000"
        varchar layout "grid | carousel | alternating"
        int sort_order "único"
        boolean is_visible
        timestamptz created_at
        timestamptz updated_at
        varchar updated_by
    }
    SECTION_IMAGE {
        uuid id PK
        uuid section_id FK
        varchar image_key "ruta en almacenamiento"
        varchar alt_text "5-150"
        varchar caption "opcional, máx. 300"
        int sort_order
        int width
        int height
        timestamptz created_at
        timestamptz updated_at
    }
    SECTION ||--o{ SECTION_IMAGE : contiene

    FOOTER_SETTINGS {
        int id PK "siempre 1"
        varchar logo_image_key "opcional"
        varchar logo_alt
        varchar tagline "máx. 160"
        varchar phone "10 dígitos"
        varchar email
        varchar address "máx. 200"
        varchar maps_url "https"
        varchar whatsapp_number "52 + 10 dígitos"
        varchar whatsapp_message "máx. 200"
        varchar business_hours "máx. 200"
        varchar copyright_name
        text privacy_notice "aviso de privacidad"
        timestamptz updated_at
        uuid updated_by FK
    }
    SOCIAL_LINK {
        uuid id PK
        varchar network "facebook | instagram | tiktok | youtube | linkedin | x | other"
        varchar label "solo si network = other"
        varchar url "https"
        int sort_order
        boolean is_visible
    }
    ADMIN_USER {
        uuid id PK
        varchar name
        varchar email "único"
        varchar password_hash "ASP.NET Identity"
        boolean is_active
        boolean must_change_password
        timestamptz last_login_at
        timestamptz created_at
    }
    ADMIN_USER ||--o{ SECTION : "updated_by"
    ADMIN_USER ||--o{ FOOTER_SETTINGS : "updated_by"
```

> `ADMIN_USER` es una simplificación: en la implementación son las tablas de **ASP.NET Core Identity** (`AspNetUsers`, etc.) con columnas extra. Todas las tablas de contenido referencian al usuario en `updated_by`.

**Notas de diseño:**

- `site_settings` tiene una restricción `CHECK (id = 1)` para garantizar un solo registro.
- `section.sort_order` lleva un índice único. Para reordenar se actualiza el orden de todas las afectadas en **una sola transacción**.
- `section_image.section_id` usa `ON DELETE CASCADE`. El borrado de archivos en el almacenamiento lo hace la aplicación después de confirmar la transacción.
- En la BD se guarda la **clave** de la imagen (por ejemplo, `sections/7f3a…/1600.webp`), no la URL completa. Así se puede cambiar de proveedor o de CDN sin migrar datos.
- `width` y `height` permiten que el sitio público reserve el espacio de la imagen y no "salte" al cargar.
- `section.layout` lleva un `CHECK (layout IN ('grid','carousel','alternating'))`.
- **Vista pública** `v_public_page`: une Home, secciones **visibles**, imágenes en orden, footer y redes **visibles**. **Nunca** incluye datos de administradores. El rol de solo lectura de Nuxt tiene permiso **solo** sobre esta vista, no sobre las tablas.
- **Supabase expone por defecto una API REST automática** sobre el esquema `public`. Como no la usamos, las tablas van en un esquema propio (por ejemplo, `contenido`) que no esté expuesto, o se activa RLS sin políticas en `public`. Así nadie puede leer ni escribir con la llave pública de Supabase.

---

## 10. Endpoints de la API (borrador)

### API de administración (`/api/admin`, requiere sesión)

| Método | Ruta | Acción |
|---|---|---|
| POST | `/auth/login` | Iniciar sesión |
| POST | `/auth/logout` | Cerrar sesión |
| GET | `/home` | Obtener el Home |
| PUT | `/home` | Actualizar título, objetivo y alt |
| PUT | `/home/hero-image` | Subir o reemplazar la imagen principal (multipart) |
| GET | `/sections` | Listar secciones (incluye ocultas) |
| POST | `/sections` | Crear sección |
| GET | `/sections/{id}` | Detalle con imágenes |
| PUT | `/sections/{id}` | Editar título y visibilidad |
| DELETE | `/sections/{id}` | Eliminar sección y sus imágenes |
| PUT | `/sections/order` | Reordenar (envía la lista de IDs en el nuevo orden) |
| POST | `/sections/{id}/images` | Agregar una o varias imágenes (multipart) |
| PUT | `/sections/{id}/images/{imageId}` | Editar leyenda y alt |
| PUT | `/sections/{id}/images/{imageId}/file` | Reemplazar el archivo |
| DELETE | `/sections/{id}/images/{imageId}` | Eliminar imagen |
| PUT | `/sections/{id}/images/order` | Reordenar imágenes |
| GET | `/footer` | Obtener el footer con sus redes |
| PUT | `/footer` | Actualizar los campos del footer y el aviso de privacidad |
| PUT | `/footer/logo` | Subir o reemplazar el logo del footer (multipart) |
| DELETE | `/footer/logo` | Quitar el logo |
| POST | `/footer/social-links` | Agregar red social |
| PUT | `/footer/social-links/{id}` | Editar red social (URL, visibilidad) |
| DELETE | `/footer/social-links/{id}` | Eliminar red social |
| PUT | `/footer/social-links/order` | Reordenar redes |
| GET | `/users` | Listar administradores |
| POST | `/users` | Crear administrador (contraseña temporal) |
| PUT | `/users/{id}/active` | Activar o desactivar |
| POST | `/users/{id}/reset-password` | Generar nueva contraseña temporal |
| PUT | `/me/password` | Cambiar la contraseña propia |

### Lectura pública (ruta de servidor de Nuxt, sin sesión, solo GET)

| Método | Ruta | Respuesta |
|---|---|---|
| GET | `/api/page` (`server/api/page.get.ts`) | Todo lo necesario para pintar la página en **una sola llamada**: Home + secciones visibles ordenadas (con su `layout`) + imágenes con URLs por tamaño + footer |
| GET | `/api/privacy` (`server/api/privacy.get.ts`) | Texto del aviso de privacidad para `/aviso-de-privacidad` |

La página de Nuxt la consume en el servidor con `useFetch('/api/page')`. Así el HTML llega completo a Google.

**Ejemplo de respuesta de `/api/page`:**

```json
{
  "home": {
    "title": "Café Luna",
    "objective": "Café de especialidad en el centro de León.",
    "heroImage": {
      "alt": "Barra del café con luz de mañana",
      "width": 1920, "height": 1080,
      "srcset": {
        "400": "https://cdn.ejemplo.com/home/ab12/400.webp",
        "800": "https://cdn.ejemplo.com/home/ab12/800.webp",
        "1600": "https://cdn.ejemplo.com/home/ab12/1600.webp"
      }
    }
  },
  "sections": [
    {
      "id": "7f3a…",
      "title": "Nuestro café",
      "description": "Trabajamos directo con productores de Veracruz y Chiapas.",
      "layout": "carousel",
      "images": [
        {
          "alt": "Taza de capuchino",
          "caption": "Capuchino con leche de la región",
          "width": 1600, "height": 1067,
          "srcset": { "400": "…", "800": "…", "1600": "…" }
        }
      ]
    }
  ],
  "footer": {
    "logo": { "url": "https://img.ejemplo.com/footer/c9d1/logo.webp", "alt": "Café Luna" },
    "tagline": "Tu pausa, bien hecha",
    "phone": "4771234567",
    "email": "hola@cafeluna.mx",
    "address": "Calle Madero 123, Centro, León, Gto.",
    "mapsUrl": "https://maps.app.goo.gl/…",
    "whatsapp": { "number": "524771234567", "message": "Hola, quiero información" },
    "businessHours": "Lun–Vie 8:00–20:00 · Sáb 9:00–14:00",
    "copyrightName": "Café Luna",
    "hasPrivacyNotice": true,
    "socialLinks": [
      { "network": "instagram", "url": "https://instagram.com/cafeluna" },
      { "network": "facebook", "url": "https://facebook.com/cafeluna" }
    ]
  },
  "updatedAt": "2026-11-23T18:00:00Z"
}
```

---

## 11. Flujos principales

### Agregar una sección con imágenes

```mermaid
sequenceDiagram
    actor Admin
    participant AW as admin-web
    participant AA as admin-api
    participant ST as Almacenamiento
    participant DB as PostgreSQL

    Admin->>AW: Clic en "Nueva sección"
    AW->>AA: POST /sections {title, isVisible:false}
    AA->>DB: INSERT section (sort_order = último + 1)
    AA-->>AW: 201 sección creada (oculta)
    Admin->>AW: Selecciona imágenes y escribe leyenda y alt
    AW->>AW: Valida formato, tamaño y campos
    AW->>AA: POST /sections/{id}/images (multipart)
    AA->>AA: Valida contenido, quita EXIF, genera WebP 400/800/1600
    AA->>ST: Sube archivos
    AA->>DB: INSERT section_image
    AA-->>AW: 201 imágenes agregadas
    Admin->>AW: Marca la sección como visible
    AW->>AA: PUT /sections/{id} {isVisible:true}
    AA->>DB: Valida RN-11 y actualiza
    AA-->>AW: 200 OK
    Note over AA: El sitio público lo muestra al expirar la caché (≤ 5 min)
```

### Estados de una sección

```mermaid
stateDiagram-v2
    [*] --> Oculta: crear
    Oculta --> Visible: mostrar (requiere ≥ 1 imagen)
    Visible --> Oculta: ocultar
    Visible --> Oculta: se elimina su última imagen
    Oculta --> [*]: eliminar
    Visible --> [*]: eliminar
```

---

## 12. Historias de usuario

**HU-01: Editar el Home**
Como administrador, quiero cambiar la imagen principal, el título y el objetivo, para mantener actualizada la portada sin pedir ayuda técnica.

- **CA1:** *Dado* que inicié sesión, *cuando* subo una imagen JPG de 3 MB y 2000 px de ancho y guardo, *entonces* veo la nueva imagen en la vista previa y un mensaje "Cambios guardados".
- **CA2:** *Dado* que subo un archivo PDF renombrado a `.jpg`, *cuando* intento guardar, *entonces* el sistema lo rechaza con "El archivo no es una imagen válida".
- **CA3:** *Dado* que dejo el título vacío, *cuando* intento guardar, *entonces* veo "El título es obligatorio" junto al campo y no se guarda nada.
- **CA4:** *Dado* que guardé cambios, *cuando* abro el sitio público después de 5 minutos, *entonces* veo el nuevo contenido.

**HU-02: Crear una sección con imágenes**
Como administrador, quiero agregar una sección con varias imágenes y sus leyendas, para mostrar productos o momentos del negocio.

- **CA1:** *Dado* que creo una sección, *cuando* se guarda, *entonces* queda **oculta** y al final de la lista.
- **CA2:** *Dado* que la sección no tiene imágenes, *cuando* intento hacerla visible, *entonces* veo "Agrega al menos una imagen para mostrar esta sección".
- **CA3:** *Dado* que agrego 3 imágenes con alt y leyenda, *cuando* hago visible la sección, *entonces* aparece en el sitio público con las 3 imágenes en el orden en que las dejé.

**HU-03: Reordenar secciones**
Como administrador, quiero cambiar el orden de las secciones arrastrándolas, para destacar lo más importante.

- **CA1:** *Dado* que hay 4 secciones, *cuando* arrastro la 4 a la posición 1 y suelto, *entonces* el orden queda 4-1-2-3 y se guarda automáticamente.
- **CA2:** *Dado* que la operación falla en el servidor, *cuando* se recibe el error, *entonces* la lista vuelve al orden anterior y se muestra un aviso.

**HU-04: Eliminar una sección**
Como administrador, quiero eliminar una sección que ya no uso, para mantener el sitio limpio.

- **CA1:** *Dado* que elijo eliminar la sección "Promociones" con 5 imágenes, *cuando* aparece la confirmación, *entonces* dice "¿Eliminar la sección Promociones y sus 5 imágenes? Esta acción no se puede deshacer".
- **CA2:** *Dado* que confirmo, *cuando* termina la operación, *entonces* la sección y sus imágenes desaparecen de la lista, del almacenamiento y del sitio público, y el resto de las secciones se reordena sin huecos.

**HU-05: Ver el sitio público**
Como visitante, quiero ver la portada y las secciones rápidamente desde mi celular, para conocer el negocio.

- **CA1:** *Dado* que abro el sitio en un celular con 4G, *cuando* carga, *entonces* la imagen principal aparece en menos de 2.5 s y se usa la versión de 800 px, no la de 1600.
- **CA2:** *Dado* que la API no responde, *cuando* abro el sitio, *entonces* veo "Estamos actualizando el sitio, vuelve en unos minutos" en lugar de una pantalla en blanco.

**HU-06: Editar el footer**
Como administrador, quiero actualizar los datos de contacto, redes y horario del footer, para que los clientes puedan contactarnos con información correcta.

- **CA1:** *Dado* que dejo vacío el campo "Dirección", *cuando* guardo, *entonces* el footer del sitio público no muestra la dirección ni deja un hueco.
- **CA2:** *Dado* que capturo el WhatsApp `524771234567` y el mensaje "Hola, quiero información", *cuando* un visitante toca el botón, *entonces* se abre WhatsApp con ese número y el mensaje ya escrito.
- **CA3:** *Dado* que elijo la red "Instagram" y pego un enlace de facebook.com, *cuando* guardo, *entonces* veo el aviso "Este enlace no parece de Instagram. ¿Guardar de todos modos?".
- **CA4:** *Dado* que el aviso de privacidad tiene texto, *cuando* abro el sitio, *entonces* el footer muestra "Aviso de privacidad" y el enlace lleva a `/aviso-de-privacidad`.

**HU-07: Gestionar administradores**
Como administrador, quiero dar de alta a otra persona para que me ayude a mantener el sitio, sin compartir mi contraseña.

- **CA1:** *Dado* que creo a "Luis" con su correo y una contraseña temporal, *cuando* Luis inicia sesión por primera vez, *entonces* el sistema le pide cambiar la contraseña antes de entrar.
- **CA2:** *Dado* que soy el único administrador activo, *cuando* intento desactivarme, *entonces* el sistema lo impide con "Debe existir al menos un administrador activo".
- **CA3:** *Dado* que desactivo a Luis mientras tiene sesión abierta, *cuando* Luis intenta guardar un cambio, *entonces* su sesión se cierra y no se guarda nada.
- **CA4:** *Dado* que Luis editó una sección, *cuando* veo la lista de secciones, *entonces* aparece "Modificado por Luis · 23/11/2026 18:05".

---

## 13. Fuera de alcance en la versión 1

- Varias páginas (Nosotros, Contacto, etc.); en la versión 1 hay una sola página.
- Otros tipos de sección (texto largo, video, formulario, mapa).
- Borradores y programar publicaciones.
- Historial de versiones y deshacer.
- Varios idiomas.
- Varios usuarios con roles distintos.
- Formulario de contacto.
- Footer con columnas o enlaces libres (la versión 1 usa campos fijos).
- Recuperar la contraseña por correo ("¿Olvidaste tu contraseña?"). En la versión 1, otro administrador la restablece.
- Autenticación de dos factores (2FA) para administradores. Muy recomendable para la versión 2.
- Varios sitios o clientes en el mismo admin (multi-cliente).

Se listan para tenerlas en cuenta en el diseño del modelo de datos sin implementarlas todavía.

---

## 14. Preguntas abiertas

| # | Pregunta | Por qué importa | Propuesta por defecto |
|---|---|---|---|
| P-01 | ~~¿Confirmamos la Opción A?~~ | — | ✅ **D-01:** Opción A |
| P-02 | ~~¿Varias imágenes por sección o una?~~ | — | ✅ **D-02:** varias, cada una con leyenda |
| P-03 | ~~¿Texto descriptivo en la sección?~~ | — | ✅ **D-02:** sí (título + texto + imágenes) |
| P-04 | ~~¿Cómo se muestran las imágenes?~~ | — | ✅ **D-08:** el admin elige por sección |
| P-05 | ~~¿SEO fuerte?~~ | — | ✅ **D-03:** sí → Nuxt |
| P-06 | ~~¿Cuántos administradores?~~ | — | ✅ **D-11:** varios, mismo permiso |
| P-07 | ~~¿Un sitio o varios clientes?~~ | — | ✅ **D-04:** un solo sitio |
| P-08 | ¿Qué tan rápido deben verse los cambios en el sitio público? | Tiempo de caché | 5 minutos |
| P-09 | ¿Dominio ya definido? | Configuración de DNS, CDN de imágenes y despliegue | Hosting decidido: Cloudflare + Supabase + R2 (D-05 a D-07). Falta el dominio |
| P-10 | ~~¿Enlaces a redes y WhatsApp?~~ | — | ✅ **D-09/D-10:** en el footer administrable |
