# public-web

Sitio público: Nuxt 4 (Vue 3 + TypeScript) con SSR, publicado en **Cloudflare Pages** (preset de Nitro `cloudflare_pages`). Lee la BD con un rol de solo lectura y crea pedidos solo mediante funciones acotadas de PostgreSQL (D-05, D-13). Creado en INF-007.

## Requisitos

Node.js LTS (`^22.18` o `>=24.12`).

## Comandos

```bash
npm install            # también ejecuta `nuxt prepare` (genera tipos en .nuxt/)
npm run dev            # SSR local en http://localhost:3000 (el servidor corre en Node)
npm run lint           # ESLint (@nuxt/eslint); lint:fix para corregir
npm run typecheck      # nuxt typecheck (vue-tsc)
npm test               # Vitest una vez; test:watch para modo observación
npm run build          # build para Cloudflare Pages en dist/
npm run preview        # sirve el build localmente
```

## Estructura

```text
app/
├── app.vue              ← raíz (NuxtPage)
└── pages/index.vue      ← página de inicio provisional
server/
└── api/health.get.ts    ← GET /api/health → { "status": "ok" }
build/
└── forbid-node-modules.ts  ← plugin de build: bloquea módulos de Node sin soporte en Cloudflare
test/unit/               ← pruebas Vitest de lógica pura
```

## Cloudflare

- `npm run build` genera `dist/` con `_worker.js/` (SSR y `/server/api`), los estáticos y `wrangler.json`. Se publica con `npx wrangler pages deploy dist` o con la integración Git de Pages (INF-010).
- `nodeCompat: true` activa el flag `nodejs_compat`, que necesitará el cliente de PostgreSQL de las rutas de servidor.
- **Módulos de Node prohibidos.** En Cloudflare no existen `fs`, `child_process`, `worker_threads`, `vm` y otros (lista en `build/forbid-node-modules.ts`). Nitro los sustituiría por imitaciones vacías y la ruta fallaría recién en producción, así que el build **falla** si código propio los importa:

  ```text
  "node:fs" no está disponible en Cloudflare y no puede usarse en el código del servidor (importado desde server/api/...)
  ```

  El filtro solo actúa en `npm run build`; en `npm run dev` el servidor corre en Node y no lo aplica.

## Seguridad HTTP (SEC-013)

**Encabezados en todas las respuestas** (páginas, `/api/*` y estáticos):

| Encabezado | Valor |
|---|---|
| `Strict-Transport-Security` | `max-age=31536000; includeSubDomains` |
| `X-Content-Type-Options` | `nosniff` |
| `X-Frame-Options` | `DENY` |
| `Referrer-Policy` | `strict-origin-when-cross-origin` |
| `Permissions-Policy` | Cámara, micrófono, geolocalización, pagos y USB desactivados |
| `Cross-Origin-Opener-Policy` | `same-origin` |

Están definidos en `security/headers.ts` y se aplican con `routeRules`. Nitro también los escribe en `dist/_headers` para los archivos estáticos de Cloudflare Pages.

**Content-Security-Policy de las páginas:**
- Cada respuesta HTML lleva un **nonce nuevo**, y `server/plugins/csp.ts` se lo agrega a todos sus `<script>`.
- `script-src` usa `'nonce-…' 'strict-dynamic'`, **sin `'unsafe-inline'` ni `'unsafe-eval'`**.
- Orígenes externos permitidos:
  - **Cloudflare Turnstile** (`challenges.cloudflare.com`): script e iframe.
  - **Mercado Pago:** SDK, iframes e imágenes.
  - **Imágenes de R2:** el origen se toma de `NUXT_PUBLIC_IMAGES_ORIGIN` (runtime config `imagesOrigin`, solo `https`); se configura en Cloudflare cuando exista el bucket (INF-013).
- `frame-ancestors 'none'`, `object-src 'none'`, `base-uri 'self'` y `upgrade-insecure-requests`.
- **En `npm run dev` no se aplica la CSP**, porque Vite inyecta scripts y websockets. Por eso el smoke se corre sobre el build.
- Para agregar un servicio externo, edita `EXTERNAL_ORIGINS` en `security/headers.ts` y su prueba.

**Smoke del build** (`npm run build && npm run test:e2e`):
- Levanta `dist/` con `wrangler pages dev`, el mismo runtime de Cloudflare, y la abre con Playwright (Edge en local, Chromium en CI).
- Comprueba:
  - que la página hidrata sin ninguna violación de CSP;
  - que cada respuesta trae un nonce nuevo y todos los scripts lo usan;
  - que los encabezados están en páginas y API;
  - que no hay scroll horizontal a 360 px.
- Si la CSP bloquea los scripts, la prueba falla. Se comprobó quitando el nonce a propósito.

**Límite de peticiones (pendiente de configurar en Cloudflare):**
- El límite de 60 peticiones por minuto por IP en `/api/*` es una **regla de Cloudflare** (*Security → WAF → Rate limiting rules*), no código de la app. Un límite en memoria no sirve en Workers, porque cada instancia tiene la suya.
- Regla:
  - Expresión: `starts_with(http.request.uri.path, "/api/")`
  - Contar por IP.
  - Al superarlo, bloquear con respuesta **429**.
- **El plan gratuito solo permite períodos de 10 s.** Ahí el equivalente es **10 peticiones cada 10 s**, con bloqueo de 10 s.
- **Excluir `/api/webhooks/mercadopago`** cuando exista, porque esas peticiones las envía Mercado Pago, no el visitante.
- Verificación: 61 peticiones seguidas a `/api/health` deben devolver 429.
- Además, cuando el sitio esté publicado, `securityheaders.com` debe calificarlo con A o más.

## Diseño y layout (PUB-003, PUB-021)

Sistema de diseño **"Tienda local"**. Sirve para cualquier giro (D-51).

**Estilos** (en `nuxt.config.ts → css`, en este orden):

| Archivo | Qué contiene | Cómo se actualiza |
|---|---|---|
| `app/assets/css/tokens.css` | Neutros, señales, sombras, espacios, radios, tamaños, tipografía y `@font-face` | Se genera del `tokens.json` del sistema de diseño; no se edita a mano |
| `app/assets/css/tema-base.css` | Colores de marca de la paleta Base | Generado por `@sitio/tema` (`packages/tema`); `npm test -- -u`. Con la BD, `/tema.css` (PUB-037) lo sobrescribe |
| `app/assets/css/base.css` | Estilos base, foco visible, "Saltar al contenido", `prefers-reduced-motion` | A mano, solo con tokens |

**Fuente:** Inter variable autoalojada en `public/fonts/` (47 KB, con su licencia OFL) y precargada. **Iconos:** `lucide-vue-next` (versión fija), importados como componentes; sin CDN, compatible con la CSP.

**Layout** (`app/layouts/default.vue` + `app/components/AppEncabezado.vue`):
- Móvil: ☰ · logo o nombre · carrito, y el buscador a todo el ancho en la segunda fila. Desde 768 px va todo en una fila.
- El menú ☰ pone el foco en el primer enlace; Escape lo cierra y devuelve el foco al botón.
- La barra de categorías aparece solo si hay categorías marcadas "Mostrar en el menú" (D-53). La conecta PUB-038; mientras tanto `useMenuCategorias()` queda vacío.
- El nombre comercial sale de `NUXT_PUBLIC_NOMBRE_COMERCIAL` hasta que exista el logo del negocio (ADM-041).
- `/productos` y `/carrito` son páginas provisionales, hasta PUB-018 y PUB-022.

**Selector de cantidad** (`app/components/SelectorCantidad.vue`, lógica en `app/utils/cantidad.ts`):
- Respeta el mínimo, el incremento y los decimales de la unidad (RN-C05). Nunca supera el disponible ni 999.
- Si el cliente escribe un valor inválido, se corrige al múltiplo válido más cercano y se le dice por qué, en una región `aria-live`. Ejemplo: "Ajustamos a 1 pza: se vende en cantidades enteras".
- Acepta coma o punto decimal.

## Base de datos (PUB-001)

`server/utils/db.ts` → `useDb(event)` devuelve un cliente de [postgres.js](https://github.com/porsager/postgres) con un usuario miembro de `rol_public` (DB-003). Ese rol solo lee vistas públicas (`v_public_page`, `v_public_tema`…) y ejecuta las funciones que se le conceden.

- **Cadena de conexión.** Va en `runtimeConfig.databaseUrl`, que es **privado**: `NUXT_DATABASE_URL`, secreto en Cloudflare y `.dev.vars` en local. En CI, `npm run verificar-bundle` revisa el build y falla si la cadena (o un valor centinela) aparece en algún archivo público.
- **`prepare: false`.** El pooler de Supabase en modo transacción no admite sentencias preparadas.
- **Una conexión por petición.** En Cloudflare Workers un socket no se comparte entre peticiones; `server/plugins/db.ts` la cierra al terminar la respuesta.

## Imágenes (PUB-005)

`ImagenResponsiva.vue` recibe `clave`, `alt` y `origen`, y genera el `srcset` 400/800/1600 en WebP (`<clave>/<ancho>.webp`, `utils/imagenes.ts`).

- **Carga diferida.** `loading="lazy"`, salvo con `prioridad` (el hero), que va `eager` con `fetchpriority="high"`.
- **Dimensiones.** `width` y `height` evitan saltos de diseño (CLS).
- **Imagen que no carga.** Se muestra un recuadro con icono y el `alt`.

`ImagenLightbox.vue` abre la imagen grande en un `<dialog>` nativo. Atrapa el foco, cierra con Escape o clic en el fondo, y la leyenda va en `<figcaption>` y nombra el diálogo.

## Turnstile (INT-006)

`server/utils/turnstile.ts` → `verificarTurnstile(token, ip, { secreto })` consulta `siteverify` de Cloudflare.

- **Cuándo es `false`.** Un token vacío, reutilizado o vencido, un secreto vacío o que Cloudflare no responda devuelven `false`. Sin verificación no se crea el pedido.
- **Widget.** `TurnstileWidget.vue` carga el script solo donde se usa y emite `token`.
- **Llaves en local.** Las de prueba públicas de Cloudflare están documentadas en `.dev.vars.example`.

## Página y tema desde la BD (PUB-002, PUB-037)

- **`GET /api/page`.** Devuelve el JSON de `v_public_page` con caché **SWR de 5 minutos** (`defineCachedEventHandler`): la segunda llamada sale de la caché.
  - Con la BD caída responde 503 con `{ code: 'bd_no_disponible' }`, sin detalles internos, y mientras tanto se sigue sirviendo la última versión buena.
- **`GET /tema.css`.** Genera las variables de la marca con `@sitio/tema` a partir de `v_public_tema`.
  - Usa `html:root` y `html:root[data-theme="dark"]`, que ganan al `:root` de `tema-base.css` sin depender del orden de carga.
  - Tiene la misma caché de 5 minutos y siempre responde 200: sin BD, o con un color que no es hex, va la paleta Base.
  - El layout la enlaza con `<link rel="stylesheet">`, así la CSP no necesita estilos en línea.

## Home, footer y errores (PUB-004, PUB-009, PUB-012)

- **`usePagina()`** hace una sola petición a `/api/page`, que comparten el Home y el footer (misma clave de `useFetch`). Cuando la respuesta llega bien, guarda el contacto (teléfono, correo y WhatsApp) en el navegador.
- **`InicioHero.vue`** muestra el hero a todo el ancho con prioridad de carga (LCP).
  - Sin imagen, usa el fondo del color de marca (`--primary`).
  - El título usa `clamp()` y `overflow-wrap: anywhere`, así que uno largo no rompe el diseño.
- **`PieDePagina.vue`** muestra solo los campos con valor:
  - teléfono con `tel:+52…`, correo con `mailto:` y WhatsApp con `wa.me/…?text=`;
  - redes con su icono y en su orden;
  - `© <año actual> <titular>`.
  - Sin datos, queda solo la línea de copyright.
- **`ErrorServicio.vue`** aparece si `/api/page` falla: mensaje amable, "Reintentar" y el contacto guardado de una visita anterior, dentro del layout (encabezado y menú siguen funcionando).
- **`app/error.vue`** atiende cualquier otro error con un mensaje amable y reintento, o "Ir al inicio" en un 404. Nunca deja la pantalla en blanco.

## Aviso de privacidad y SEO (PUB-010, PUB-011)

- **`/aviso-de-privacidad`.** Muestra el texto de `v_public_aviso_privacidad` (`GET /api/aviso-privacidad`, con caché de 5 minutos) como texto con sus saltos de línea, nunca como HTML. Sin texto responde 404, y el footer solo enlaza la página si el aviso existe (`hasPrivacyNotice`).
- **SEO del Home.**
  - `useSeoMeta` pone título, descripción y Open Graph, con la imagen del hero en 1600 px.
  - `twitter:card` es `summary_large_image` si hay hero.
  - El JSON-LD `LocalBusiness` (`utils/seo.ts`) omite los campos vacíos y escapa `<`. El plugin de CSP le pone nonce como a todo `<script>`.

## Tienda y catálogo (PUB-013 a PUB-020, PUB-022 a PUB-025, PUB-034, PUB-038)

Rutas de lectura en `server/api`, con la lógica en `server/utils/tienda.ts` y `server/utils/catalogo.ts`. Una falla de la BD es un 503 con `{ code: 'bd_no_disponible' }`, sin detalles internos.

| Ruta | Caché | Notas |
|---|---|---|
| `GET /api/branches`, `/api/categories`, `/api/brands`, `/api/store` | 60 s | Sucursales activas, categorías y marcas con productos públicos, configuración de la tienda y métodos de pago activos |
| `GET /api/delivery-zones?sucursal=` | 60 s | Sucursal desconocida o inactiva → 404. Lista vacía hasta que existan las zonas |
| `GET /api/products?sucursal=&q=&categoria=&marca=&orden=&pagina=` | 30 s por consulta | 24 por página. Búsqueda sin acentos (nombre, SKU, código de barras, descripción corta, marca y categoría) con `fn_public_productos`. `orden`: `relevancia` (por omisión con `q`), `nombre` (sin `q`), `precio_asc`, `precio_desc`. Página < 1 o no entera, orden desconocido o sucursal que no es UUID → 400 `parametro_invalido` con el `campo` |
| `POST /api/cart/validate` | — | Recibe `{ sucursal, lineas: [{ slug, cantidad, precio }] }` (hasta 50) y devuelve, por línea, el precio y el disponible actuales y sus `cambios` (`precio`, `disponible`, `no_disponible`). No modifica nada. Cuerpo inválido → 400 `carrito_invalido` |
| `GET /api/cp/{cp}` | 1 día | PUB-034: colonias, municipio y estado de `v_public_codigo_postal`. Formato inválido → 400 `cp_invalido`; CP que no está en el catálogo → 404 |
| `GET /api/products/{slug}?sucursal=` | 30 s | Ficha con descripción completa, unidad, hasta 5 fotos (la principal primero) y disponible de la sucursal (o el total sin ella). No publicado o inexistente → 404 |

- **Sucursal (PUB-016).** `useSucursal()` carga `/api/branches` en el navegador y aplica `resolverSucursal` (`app/utils/sucursal.ts`): con una sola, se usa sin preguntar; con varias, vale la guardada en `localStorage` (`sitio.sucursal`) solo si sigue activa, y si no, `/productos` muestra `SelectorSucursal` antes del catálogo. Sin almacenamiento (modo privado) la elección dura la visita.
- **Sucursal y tienda en el encabezado (PUB-017).** El layout muestra `AvisoTienda`: la sucursal elegida con "Cambiar" (si hay más de una; lleva a `/productos` con el selector) y, si la tienda está cerrada, el aviso con el mensaje del negocio (`useTienda()` lee `/api/store` una vez).
- **Catálogo (PUB-018).** `/productos` lee los filtros de la URL (`q`, `categoria`, `marca`, `orden`; `app/utils/catalogo.ts`), así un enlace se puede compartir. La primera página se pinta en el servidor (SEO) y "Cargar más" agrega las siguientes en el navegador. `TarjetaProducto` enlaza a la ficha y marca "Agotado" (menos que la cantidad mínima) o "Últimas piezas" (en el umbral de la tienda o menos). Sin resultados, sugiere cambiar la búsqueda y ofrece "Limpiar filtros".
- **Tarjeta de producto (PUB-019).** Muestra el precio por unidad ("$18.50 / m") y "Últimas N" cuando quedan en el umbral o menos. "Agregar" pone la cantidad mínima de la unidad y se deshabilita si está agotado. Sin foto, se ve un recuadro con icono.
- **Revisión del carrito (PUB-023).** Al abrir `/carrito` se llama a `/api/cart/validate`. `aplicarValidacion` actualiza los precios, explica cada cambio y conserva las cantidades. Lo que ya no se vende queda tachado como "Ya no disponible", con "Quitar". Si la revisión falla, el carrito sigue funcionando: el pedido recalcula todo en el servidor.
- **Ficha de producto (PUB-020).** `/productos/{slug}` se pinta en el servidor con galería (`GaleriaProducto`: miniaturas y lightbox), precio por unidad, cantidad con las reglas de la unidad (`SelectorCantidad`, tope = disponible) y "Agregar al carrito". Las meta Open Graph llevan nombre, descripción (`descripcionSeo`, hasta 160) y la foto en 1600 px. Si no existe o ya no se vende, muestra "No encontramos este producto" con enlace al catálogo (`noindex`).
- **Cambio de sucursal con carrito (PUB-024).** Si el carrito tiene productos de otra sucursal, `DialogoCambioSucursal` pregunta:
  - **Conservar los disponibles.** Revalida contra la nueva sucursal (`conservarCompatibles`) y lista lo que se quitó.
  - **Vaciar el carrito.**
  - **Cancelar.** La sucursal no cambia.
- **Página del carrito (PUB-025).** Cantidades, subtotal informativo (el total con envío se calcula al confirmar) y "Continuar" hacia `/checkout`, deshabilitado si la tienda está cerrada. Vacío: mensaje con enlace al catálogo. `/checkout` es provisional hasta PUB-026.
- **Carrito (PUB-022).** Funciones puras en `app/utils/carrito.ts` (agregar suma si ya estaba, cambiar, quitar, vaciar) y `useCarrito()`, que guarda en `localStorage` (`sitio.carrito`) y actualiza el contador del encabezado. `plugins/carrito.client.ts` lo recupera al abrir el sitio. Si `localStorage` no está disponible, el carrito vive en memoria. El carrito pertenece a una sucursal: al cambiarla se vacía y se avisa, porque el disponible es otro.
- **Menú de categorías (PUB-038).** `useMenuCategorias()` lee `/api/categories` y deja solo las de "Mostrar en el menú", en su orden. `BarraCategorias.vue` (escritorio) se desplaza dentro de sí misma y agrupa en "Más" a partir de la novena; en móvil van dentro del menú ☰. La activa lleva `aria-current="page"`. Si la ruta falla, el menú queda con Inicio y Productos, sin error visible.

## Checkout y pedidos (PUB-026 a PUB-031)

`/checkout` tiene tres pasos; las reglas viven en `app/utils/checkout.ts` y son solo ayuda: `fn_crear_pedido` vuelve a validar todo y calcula precios, envío y total.

1. **Entrega.** Recoger en mostrador (dirección y horario de la sucursal, sin envío) o a domicilio: zona de `GET /api/delivery-zones` (vista `v_public_zona_entrega`), costo de envío y compra mínima; si no se alcanza, se dice cuánto falta.
2. **Tus datos.** Nombre, teléfono a 10 dígitos, correo opcional y nota. A domicilio, dirección con CP → colonia (`GET /api/cp/{cp}`). Errores junto al campo y resumen arriba al continuar. Con **Necesito factura** (PUB-028) aparecen RFC, razón social, régimen, uso del CFDI, CP fiscal y correo; el RFC define el tipo de persona (12 = moral, 13 = física) y filtra regímenes, y el régimen filtra los usos (`GET /api/sat/fiscal`, vistas `v_public_regimen_fiscal` y `v_public_uso_cfdi`).
3. **Pago.** Métodos activos según la entrega (efectivo en mostrador solo al recoger; efectivo a domicilio solo a domicilio), resumen con total, casilla obligatoria del aviso de privacidad y Turnstile. Sin las tres cosas el botón está deshabilitado y dice por qué.

`POST /api/orders` (`server/utils/orden.ts`): revisa la forma del cuerpo, verifica Turnstile y llama a `fn_crear_pedido`. Nunca recibe precios ni totales. Responde `201 { folio, token, total, urlPago }`; al confirmar se vacía el carrito y se abre `/pedido/{token}`.

| Estado | `data.code` | Qué ve el cliente |
|---|---|---|
| 400 | `pedido_invalido` | Revisa tus datos |
| 403 | `turnstile_invalido` | Vuelve a intentarlo (se pide otra verificación) |
| 409 | `stock_insuficiente`, `producto_no_disponible`, `cantidad_invalida`, `sucursal_inactiva` | Ir al carrito |
| 409 | `minimo_no_alcanzado`, `zona_invalida` | Cambiar la entrega |
| 409 | `datos_invalidos` | Revisar mis datos |
| 409 | `tienda_cerrada`, `limite_pedidos`, `metodo_inactivo` | Mensaje y se queda en el paso de pago |
| 503 | `bd_no_disponible` | Problema de conexión; el carrito sigue guardado |

Ningún error borra lo capturado. Pendiente: la URL de pago con tarjeta (INT-002); mientras tanto `urlPago` es `null`.

## Contrato con la BD (QA-009)

`server/contrato-bd.json` lista las columnas y tipos de cada vista pública y la firma de cada función pública. Lo comprueban dos pruebas:

- **Backend (`ContratoVistasPublicasTests`).** La BD coincide con el archivo. Renombrar una columna en una migración hace fallar CI.
- **Sitio (`test/unit/contrato-bd.spec.ts`).** Las consultas de `server/` solo usan vistas, funciones y columnas del archivo.

## Pruebas

- Vitest (`test/unit/**/*.spec.ts`): entorno `node` para lógica pura. Los componentes que no usan auto-imports de Nuxt se prueban con `@vue/test-utils` en `jsdom`; se indica con `// @vitest-environment jsdom` al inicio del archivo.
- Playwright (`e2e/`) sobre el build real con `wrangler pages dev`: seguridad (SEC-013) y layout (PUB-003), con revisión de accesibilidad de axe (WCAG 2.2 AA) a 360 px y 1280 px.
- `npm test` usa `scripts/vitest.mjs`: en Windows, si la terminal abre la carpeta como `c:\...` (minúscula, como VS Code), Vitest carga sus módulos dos veces y falla con *"failed to find the current suite"*. El script lo evita (mismo caso que en `admin-web`).

## Integración continua

Workflow: [`.github/workflows/public-web.yml`](../.github/workflows/public-web.yml) (INF-010). Corre en cada PR que toca `public-web/` o el propio workflow, en push a `main` y manualmente.

Pasos (Node 24, `npm ci`): `lint` → `typecheck` → `test` → `build` (incluye el bloqueo de módulos de Node sin soporte en Cloudflare) → smoke con Playwright sobre `wrangler pages dev` (`test:e2e`). Si uno falla, el check **`public-web`** queda en rojo.

**Bloqueo del merge:** en GitHub, *Settings → Branches → main* → "Require status checks to pass" con el check `public-web`. Requiere el repositorio en GitHub (INF-001).

## Notas

- `npm audit` reporta vulnerabilidades moderadas en `minimatch`, que llegan a través de herramientas de build (`readdir-glob`), no del código que se publica.
- En redes con proxy que re-firma TLS, `nuxi` avisa que no puede consultar `api.nuxt.com`; no afecta el build.
