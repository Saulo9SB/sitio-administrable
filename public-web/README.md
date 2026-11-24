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

## Pruebas

- Vitest en entorno `node` para lógica pura (`test/unit/**/*.spec.ts`). Para componentes con entorno Nuxt se agregará `@nuxt/test-utils` cuando haga falta.
- `npm test` usa `scripts/vitest.mjs`: en Windows, si la terminal abre la carpeta como `c:\...` (minúscula, como VS Code), Vitest carga sus módulos dos veces y falla con *"failed to find the current suite"*. El script lo evita (mismo caso que en `admin-web`).

## Integración continua

Workflow: [`.github/workflows/public-web.yml`](../.github/workflows/public-web.yml) (INF-010). Corre en cada PR que toca `public-web/` o el propio workflow, en push a `main` y manualmente.

Pasos (Node 24, `npm ci`): `lint` → `typecheck` → `test` → `build` (incluye el bloqueo de módulos de Node sin soporte en Cloudflare). Si uno falla, el check **`public-web`** queda en rojo.

**Bloqueo del merge:** en GitHub, *Settings → Branches → main* → "Require status checks to pass" con el check `public-web`. Requiere el repositorio en GitHub (INF-001).

## Notas

- `npm audit` reporta vulnerabilidades moderadas en `minimatch`, que llegan a través de herramientas de build (`readdir-glob`), no del código que se publica.
- En redes con proxy que re-firma TLS, `nuxi` avisa que no puede consultar `api.nuxt.com`; no afecta el build.
