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

### Pruebas de interfaz (Playwright)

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

| Componente | Uso |
|---|---|
| `EstadoBadge` | `<EstadoBadge tipo="pago" estado="pagado" />`. Texto, icono y tono salen del diccionario único `estados.ts`, el del sistema de diseño. Pago y entrega van siempre en badges separados. |
| `ConfirmarAccion` | Confirmación de acciones irreversibles. El mensaje dice la consecuencia; el botón para salir es "Volver". Con `motivo="…"` el motivo es obligatorio (mínimo 5 caracteres) y el error aparece junto al campo. Escape cierra sin confirmar. |
| `EstadoVacio` | Qué pasa y qué hacer, con acciones en el slot `acciones`. |

Colores: `src/assets/tokens-estado.css` trae los colores de señal del sistema de diseño (fijos, también en `.app-dark`). `src/assets/tema-base.css` es la paleta Base generada por `@sitio/tema`; ADM-040 aplicará la del negocio. Los botones de peligro usan el `danger` del sistema (`#b3261e`, 6.5:1), porque el rojo de Aura (`#ef4444`) no pasa AA. Todos los botones miden al menos 44 px de alto.

Las pruebas de navegador (`E2E=1`) corren sin Vue DevTools: el botón que inyecta no es parte de la app y axe lo reportaba.

## Pruebas

- Vitest + `@vue/test-utils` con entorno `jsdom`.
- Al montar componentes de PrimeVue, pasar el plugin con la misma configuración de la app:

  ```ts
  mount(Componente, { global: { plugins: [[PrimeVue, primeVueOptions]] } })
  ```

- `npm test` usa `scripts/vitest.mjs`. En Windows, si la terminal abre la carpeta como `c:\...` (minúscula, como hace VS Code), Vitest carga sus módulos dos veces y todas las pruebas fallan con *"failed to find the current suite"*. El script arranca Vitest con la letra de unidad en mayúscula. Si ejecutas `npx vitest` directamente y ves ese error, usa `npm test`.

## Integración continua

Workflow: [`.github/workflows/admin-web.yml`](../.github/workflows/admin-web.yml) (INF-009). Corre en cada PR que toca `admin-web/` o el propio workflow, en push a `main` y manualmente.

Pasos (Node 24, `npm ci`): `lint` → `format:check` → `typecheck` → `test` → `build-only` → Playwright (`test:e2e`, Chromium). Si uno falla, el check **`admin-web`** queda en rojo.

**Bloqueo del merge:** en GitHub, *Settings → Branches → main* → "Require status checks to pass" con el check `admin-web`. Requiere el repositorio en GitHub (INF-001).

## Notas

- `npm audit` reporta 5 vulnerabilidades moderadas en `glob`/`minimatch`, que llegan a través de `@vue/test-utils` (dependencia de desarrollo, no se incluye en el build). Se revisará al salir una versión corregida; `npm audit fix --force` bajaría `@vue/test-utils` a una versión con cambios incompatibles.
