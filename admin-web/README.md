# admin-web

Aplicación de administración: Vue 3 + TypeScript + Vite + Pinia + Vue Router + PrimeVue (tema Aura). Creada en INF-006 con `create-vue`.

## Requisitos

Node.js LTS (`^22.18` o `>=24.12`).

## Comandos

```bash
npm install
npm run dev            # servidor de desarrollo (http://localhost:5173)
npm run lint           # oxlint + ESLint, sin modificar archivos (lint:fix para corregir)
npm run typecheck      # vue-tsc
npm test               # Vitest una vez (test:watch para modo observación)
npm run build          # typecheck + build de producción en dist/
npm run format:check   # Prettier sin modificar (format para corregir)
```

Antes de abrir un PR deben pasar `lint`, `typecheck`, `test` y `build`.

## Estructura

```text
src/
├── main.ts              ← arranque: Pinia, Router, PrimeVue
├── plugins/primevue.ts  ← configuración única de PrimeVue (la usan main.ts y las pruebas)
├── router/index.ts      ← rutas
├── views/               ← pantallas; pruebas en views/__tests__/
└── assets/main.css      ← estilos globales mínimos (los colores vienen del tema)
```

Las pantallas reales llegan en las tareas `ADM-xxx` (ver `../task/04-Admin-Web/`).

## Layout y permisos (ADM-001)

- `components/layout/AppLayout.vue`:
  - **escritorio (992 px o más):** menú lateral fijo;
  - **pantallas menores:** barra con botón ☰ que abre el menú en un panel (PrimeVue `Drawer`);
  - incluye el enlace "Saltar al contenido" para navegar con teclado.
- `navigation/menu.ts`: secciones y opciones del menú. Cada opción declara el permiso que necesita. `menuVisible()` oculta las opciones no permitidas y las secciones que quedan vacías.
- `router/index.ts`:
  - cada ruta lleva su permiso en `meta.permiso`;
  - el guard redirige a `/403?desde=<ruta>` si el usuario no lo tiene;
  - una ruta inexistente muestra la página 404.
- `auth/permissions.ts`:
  - permisos con la convención `<módulo>.<acción>`, igual que el backend (`pedidos.ver`, `usuarios.ver`…);
  - **la lista es provisional** hasta SEC-007 y API-007.
  - **La interfaz solo oculta opciones:** quien autoriza es el backend (403).
- `stores/session.ts` guarda los permisos del usuario. Hasta que exista el login (SEC-001 y SEC-002):
  - en `npm run dev` se usan los de `VITE_DEV_PERMISSIONS` (`*` = todos, o una lista separada por comas);
  - sin esa variable, se asumen todos;
  - en el build de producción la lista empieza vacía.

  ```bash
  # probar como vendedor
  VITE_DEV_PERMISSIONS=pedidos.ver,productos.ver,clientes.ver npm run dev
  ```

### Cliente HTTP y errores (ADM-002)

`src/api/http.ts` → `api<T>(ruta, { method, body })` llama a `/api/admin` + ruta.

- **Qué envía.** Las cookies (`credentials: 'include'`), JSON, y en las escrituras el encabezado `X-XSRF-TOKEN`, leído de la cookie `XSRF-TOKEN`.
- **Errores.** Lanza `ApiError` con `tipo` (`validacion`, `no-autorizado`, `prohibido`, `no-encontrado`, `conflicto`, `servidor` o `red`), `code` (409), `campos` (400) y `reintentar()` (errores de red y 5xx).
- **401 y 403.** Un 401 va al login; un 403 llama a `alProhibido`. Ambos se conectan con `configurarHttp`.
- **Sin red.** Muestra _"Sin conexión con el servidor"_ con el botón Reintentar.
- **Formularios.** `useErroresFormulario()` reparte los errores por campo (`de('nombre')`). `ResumenErrores.vue` los lista arriba del formulario, con enlaces a `#campo-<nombre>`.
- **Desarrollo.** `npm run dev` envía `/api` a la AdminApi local (`http://localhost:5265`, o `VITE_API_TARGET`) por el proxy de Vite.

## Tema e identidad (ADM-039, ADM-040)

- **Al arrancar** (`cargarTemaInicial`), el admin lee `GET /tema` y aplica los colores con `@sitio/tema`:
  - la escala 50–950 de la marca va a PrimeVue con `updatePreset`;
  - los tokens (`--primary`, `--accent`…) van en `<style id="tema-negocio">`, con su versión `.app-dark`.
- **Si la API falla,** queda la paleta base de `tema-base.css` y la app sigue funcionando.
- **Pantalla Identidad** (`/configuracion/identidad`): paletas predefinidas o personalizada (selector de color + hex).
  - La vista previa sale del mismo generador que el sitio público, en claro y oscuro.
  - Avisa _"Ajustamos tu color para que el texto se lea"_ cuando el generador tuvo que corregir el contraste.
  - Guardar aplica el tema al admin al momento; salir con cambios sin guardar pide confirmación.
- **Logo** (ADM-041): en la misma pantalla, con texto alternativo (3 a 150) y `SubirImagen` (`uso="logo"`, `PUT /tema/logo`).
  - PNG, WebP o SVG de hasta 1 MB, validado en el navegador antes de subir; muestra el progreso.
  - Se sube aparte de los colores: si la API rechaza el archivo (p. ej. `svg_inseguro`), el mensaje sale junto al campo del logo y los colores sin guardar se conservan.
  - El logo aparece en la vista previa y en la barra superior del admin (store `identidad`); sin logo se muestra el nombre comercial (`VITE_NOMBRE_COMERCIAL`, por defecto "Administración del sitio").
  - Las imágenes se piden a `VITE_IMAGENES_ORIGEN` (el origen público de R2, igual que `NUXT_PUBLIC_IMAGES_ORIGIN` del sitio).

## Página de inicio (ADM-014)

`/contenido/inicio` (permiso `contenido.ver`):

- **Textos.** Título (3 a 120) y objetivo (10 a 1000), cada uno con contador `n/máximo`; se guardan con `PUT /home`. Los errores (del navegador o del 400 de la API) salen junto a cada campo y en el resumen.
- **Imagen principal.** Texto alternativo (5 a 150, con contador) y `SubirImagen` (`uso="hero"`, `PUT /home/hero`, al menos 1600 px). Sin alt no se sube; el error de la imagen sale junto a la imagen y el del alt junto al alt. Subirla no borra los textos sin guardar.
- **Vista previa.** Imita el hero del sitio público: la imagen de fondo (variante de 1600 px) con el título y el objetivo encima; sin imagen, fondo del color de marca. Se actualiza mientras se escribe.

## Catálogo de marcas (ADM-042)

`/catalogos/marcas` (permiso `productos.ver`):

- lista con búsqueda y cuántos productos usan cada marca;
- alta y edición en un diálogo;
- orden por arrastre (sin búsqueda activa) o con los botones subir y bajar;
- activar y desactivar. Si la marca tiene productos publicados, se pide confirmación diciendo cuántos.

## Subida de imágenes (ADM-013)

`SubirImagen.vue` (`uso`: hero, seccion, producto o logo; `ruta`: endpoint de la API; `metodo`: POST o PUT).

- **Cómo se elige.** Arrastrar y soltar o el botón "Elegir imagen".
- **Validación antes de subir** (`imagenes.ts`), con las mismas reglas que API-016:
  - formato por los primeros bytes (JPG, PNG o WebP; el logo: PNG, WebP o SVG);
  - ≤ 5 MB (el logo, ≤ 1 MB);
  - ancho mínimo según el uso (un SVG no tiene ancho mínimo).

  Un archivo inválido nunca llega a la API. `antesDeSubir` permite frenar la subida (p. ej. falta el alt).

- **Progreso.** Sube con `XMLHttpRequest`, porque `fetch` no informa el progreso de subida, y emite `subida` o `error`.
- **Errores de la API.** El del archivo (`detail` o `errors.archivo`) se muestra en el componente; los de otros campos (`errors.alt`) se emiten en `error` para mostrarlos junto a su campo.

## Sesión y login (ADM-003)

- **Guard del router** (`sesionGuard`). La primera vez consulta `/auth/me`. Sin sesión lleva a `/login?desde=…`; con contraseña temporal, solo deja entrar a `/cambiar-contrasena`.
- **Pantallas.** `/login` y `/cambiar-contrasena` se muestran sin el menú lateral (`meta.sinLayout`).
- **Mensaje de error del login.** Es el mismo para toda falla, para no revelar si el correo existe, y avisa del bloqueo de 15 minutos tras varios intentos. Si el usuario tiene MFA, aparece el campo del código.
- **Cambio de contraseña.** Valida en el navegador (10+ caracteres con letras y números, `auth/contrasena.ts`) y la API vuelve a validar.
- **Sesión vencida.** Un 401 en cualquier petición lleva al login sin recargar (`configurarHttp` en `main.ts`).
- **Botón "Salir".** Está en la barra superior y llama a `/auth/logout`.
- **Modo sin login.** Si `VITE_DEV_PERMISSIONS` está definido en `npm run dev` (lo usan las pruebas E2E), la sesión se da por iniciada con esos permisos y no se llama a la API.

## Seguridad de la cuenta (ADM-004, ADM-005)

- **`/cuenta/seguridad`** activa la verificación en dos pasos, que es **opcional** (D-56). Está en el menú lateral, sección **Mi cuenta → Seguridad de mi cuenta**, visible para cualquier usuario con sesión.
  - Muestra el QR, generado como SVG con `qrcode`, y la clave para capturarla a mano.
  - Verifica el primer código; un código incorrecto muestra el error sin borrar lo escrito.
  - Al terminar entrega los códigos de recuperación, que no se vuelven a mostrar.
- **MFA obligatorio (apagado por defecto).** Solo si la API se configura con `Auth:MfaObligatorioAdministrador=true` responde 403 `mfa_obligatorio` (SEC-006), y entonces el admin lleva a esa pantalla.
- **Encabezado.** Muestra el nombre del usuario y su sucursal ("Todas las sucursales" para el Administrador) y enlaza a la seguridad de la cuenta.

## Inventario (ADM-026, ADM-027)

`/inventario` (permiso `inventario.ver`) lista las existencias de `GET /api/admin/inventory` (API-041) por producto y almacén: **físico**, **apartado** (reservado para pedidos) y **disponible** (físico − apartado), con la etiqueta _Bajo mínimo_ cuando aplica. Se filtra por nombre o SKU y por almacén. Un usuario de sucursal solo ve sus almacenes (lo filtra la API, SEC-009).

Con `inventario.ajustar` aparecen las acciones (`components/inventario/MovimientoInventario.vue`):

- **Registrar entrada / Entrada** (API-042): producto (buscador por nombre, SKU o código), almacén, cantidad mayor que 0 y una referencia opcional (factura, remisión).
- **Ajuste** (API-043): cantidad positiva o negativa y motivo obligatorio. Antes de enviarlo se explica si dejaría el físico por debajo de lo apartado o en negativo ("El físico es 10 y hay 3 apartados para pedidos: lo más que puedes restar es 7"); si la API responde 409 `ajuste_invalido` (p. ej. entró un pedido mientras tanto) también se explica.
- El stepper avanza según la unidad del producto: su incremento o, si no tiene, 1 / 10^decimales (PZA de 1 en 1; KG con 3 decimales, de 0.001). Una cantidad con más decimales de los que admite la unidad se marca antes de enviar.

La pantalla tiene tres pestañas:

- **Existencias**: la tabla anterior, con la columna _Mínimo_ y la acción **Mínimo** (API-045, `PUT /inventory/{producto}/{almacen}/minimum`; 0 = sin alerta).
- **Movimientos** (ADM-027, API-044): historial más reciente primero, paginado en el servidor (25, 50 o 100), con filtros de fecha _desde/hasta_ y tipo (entrada, ajuste, apartado para pedido, liberación, venta, entrega). Cantidades negativas en rojo. Fechas al revés se marcan sin llamar a la API; sin movimientos se explica por qué puede estar vacío.
- **Alertas de mínimo** (ADM-027, `GET /inventory/alerts`): los productos cuyo disponible llegó a su mínimo, con el total en la pestaña y accesos a _Registrar entrada_ y _Cambiar mínimo_.

## Zonas de entrega (ADM-029)

`/zonas-entrega` (permiso `configuracion.ver`; editar pide `configuracion.editar`) lista por sucursal las zonas de `GET /api/admin/delivery-zones` (API-049): códigos postales, costo de envío ("Gratis" si es 0), compra mínima y si está activa. El formulario captura los códigos postales uno por renglón o separados por coma: `37000` cubre todo el CP y `37000 Centro` solo esa colonia (`components/zonas/cps.ts`). Un CP que no tiene 5 dígitos se marca junto al campo antes de enviar; los errores del servidor (p. ej. CP que no está en el catálogo) también aparecen ahí. El checkout de la tienda usa estas zonas (PUB-026).

## Pedidos (ADM-030 a ADM-032, ADM-034, ADM-035)

`/pedidos` lista los pedidos de `GET /api/admin/orders` (API-050), del más reciente al más antiguo, paginados en el servidor. Cada renglón muestra folio y fecha, cliente con teléfono (y la etiqueta "Factura" si la pidió), tipo de entrega y método, y **dos badges separados**: estado de pago y estado de entrega, siempre con icono y texto (`components/comunes/estados.ts`).

Filtros (RF-O02): búsqueda por folio, teléfono o nombre; estado de pago; estado de entrega; recoger/domicilio; método de pago; rango de fechas. Viven en la URL (`components/pedidos/filtros.ts`): se pueden compartir, recargar o volver con "Atrás", y cambiar un filtro regresa a la página 1. Valores desconocidos en la URL se ignoran. Sin resultados se muestra un estado vacío con "Limpiar filtros". La sucursal la limita el servidor (SEC-009).

**Actualización en vivo** (ADM-031, `components/pedidos/polling.ts`): con la pestaña visible se consulta `GET /api/admin/orders/changes` (API-051) cada 30 s. Un pedido nuevo o recién pagado recarga la lista y el resumen, se resalta 15 s y aparece el aviso "Hay N pedidos nuevos o pagados"; el sonido (dos tonos con Web Audio) lo activa cada persona y se recuerda en el navegador. Si la red falla, la revisión sigue con espera creciente (60 s, 120 s… hasta 5 min); al volver a la pestaña se revisa de inmediato.

Al hacer clic en un renglón o en el folio se abre el **detalle** en un panel lateral (ADM-032, `GET /api/admin/orders/{id}`, API-052): cliente, entrega y dirección, nota, estado del inventario, productos y totales, datos de factura (con aviso si difieren del cliente del catálogo), pagos e historial. El pedido abierto queda en la URL (`?pedido=id`) sin recargar la lista; un 404 dice "Pedido no encontrado o de otra sucursal".

En el detalle (ADM-034): **Llamar** (`tel:+52…`), **WhatsApp** (`wa.me` con el folio en el mensaje) e **Imprimir nota**. La nota solo existe en la impresión (CSS `@media print`): folio, cliente, entrega, dirección, productos y total, sin anchos fijos, por lo que cabe en hoja carta y en ticket de 80 mm (revisado en PDF de ambos tamaños, una página).

Arriba de la lista, el **resumen del día** (ADM-035, `GET /api/admin/orders/summary`, API-059): pedidos (y cancelados), total y cobrado, pendientes de pago, por entregar y total por método. La fecha se elige con un calendario (hoy en hora del Centro de México por omisión); un día sin pedidos muestra ceros y una falla de la API solo avisa, sin bloquear la lista.

## Pruebas de interfaz (Playwright)

```bash
npm run test:e2e
```

- Levanta Vite en el puerto 5174 con permisos de prueba.
- Prueba a 360 px y a 1280 px: sin scroll horizontal, el menú respeta los permisos, el 403 funciona al entrar por URL, el menú móvil abre y cierra, y el menú se recorre con teclado.
- **Navegador:**
  - en Windows usa el **Edge instalado** (no descarga nada);
  - en CI usa Chromium (`npx playwright install chromium`);
  - se puede cambiar con `PW_CHANNEL`.

## Componentes comunes (ADM-006)

En `src/components/comunes/`. Hay un catálogo vivo en **`/componentes`**, que **solo existe en desarrollo** y es lo que usan las pruebas e2e.

| Componente        | Uso                                                                                                                                                                                                                                       |
| ----------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `EstadoBadge`     | `<EstadoBadge tipo="pago" estado="pagado" />`. Texto, icono y tono salen del diccionario único `estados.ts`, el del sistema de diseño. Pago y entrega van siempre en badges separados.                                                    |
| `ConfirmarAccion` | Confirmación de acciones irreversibles. El mensaje dice la consecuencia; el botón para salir es "Volver". Con `motivo="…"` el motivo es obligatorio (mínimo 5 caracteres) y el error aparece junto al campo. Escape cierra sin confirmar. |
| `EstadoVacio`     | Qué pasa y qué hacer, con acciones en el slot `acciones`.                                                                                                                                                                                 |

Colores: `src/assets/tokens-estado.css` trae los colores de señal del sistema de diseño (fijos, también en `.app-dark`). `src/assets/tema-base.css` es la paleta Base generada por `@sitio/tema`; ADM-040 aplicará la del negocio. Los botones de peligro usan el `danger` del sistema (`#b3261e`, 6.5:1), porque el rojo de Aura (`#ef4444`) no pasa AA. Todos los botones miden al menos 44 px de alto.

Las pruebas de navegador (`E2E=1`) corren sin Vue DevTools: el botón que inyecta no es parte de la app y axe lo reportaba.

## Catálogos SAT, domicilio y tipos de venta (ADM-011, ADM-038)

- **`components/catalogos/BuscadorSat.vue`.** Autocompletar sobre `/catalogos/sat/prod-serv` o `/unidades`: desde 2 caracteres, espera 300 ms entre teclas, busca por clave o descripción sin acentos y muestra "Sin resultados" o un aviso si la API falla. El valor es `{ clave, descripcion }` o `null`.
- **`components/catalogos/SelectorCodigoPostal.vue`.** `v-model` con `{ codigoPostal, colonia, ciudad, estado }`.
  - Al completar los 5 dígitos consulta `/catalogos/cp/{cp}` y llena estado y municipio, que quedan editables.
  - La colonia se elige de la lista. "Otra…" abre un campo de texto libre (D-36).
  - Un CP que no está en el catálogo muestra "C.P. no encontrado".
- **Tipos de venta (`/configuracion/tipos-venta`).** Lista de `/sale-types`: Contado con "Por omisión"; Crédito en solo lectura con "Próximamente".

## Pruebas

- Vitest + `@vue/test-utils` con entorno `jsdom`.
- Al montar componentes de PrimeVue, pasar el plugin con la misma configuración de la app:

  ```ts
  mount(Componente, { global: { plugins: [[PrimeVue, primeVueOptions]] } })
  ```

- `npm test` usa `scripts/vitest.mjs`. En Windows, si la terminal abre la carpeta como `c:\...` (minúscula, como hace VS Code), Vitest carga sus módulos dos veces y todas las pruebas fallan con _"failed to find the current suite"_. El script arranca Vitest con la letra de unidad en mayúscula. Si ejecutas `npx vitest` directamente y ves ese error, usa `npm test`.

## Integración continua

Workflow: [`.github/workflows/admin-web.yml`](../.github/workflows/admin-web.yml) (INF-009). Corre en cada PR que toca `admin-web/` o el propio workflow, en push a `main` y manualmente.

Pasos (Node 24, `npm ci`): `lint` → `format:check` → `typecheck` → `test` → `build-only` → Playwright (`test:e2e`, Chromium). Si uno falla, el check **`admin-web`** queda en rojo.

**Bloqueo del merge:** en GitHub, _Settings → Branches → main_ → "Require status checks to pass" con el check `admin-web`. Requiere el repositorio en GitHub (INF-001).

## Notas

- `npm audit` reporta 5 vulnerabilidades moderadas en `glob`/`minimatch`, que llegan a través de `@vue/test-utils` (dependencia de desarrollo, no se incluye en el build). Se revisará al salir una versión corregida; `npm audit fix --force` bajaría `@vue/test-utils` a una versión con cambios incompatibles.
