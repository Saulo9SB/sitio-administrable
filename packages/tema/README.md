# @sitio/tema

Genera el tema visual del negocio a partir de **dos colores**, el de marca y el de acento, con **contraste AA garantizado**. Tareas INF-019 e INF-020, decisión D-52.

Lo usan `admin-web` y `public-web` (`"@sitio/tema": "file:../packages/tema"`), así que el admin y el sitio calculan exactamente los mismos colores. No tiene dependencias en tiempo de ejecución: corre igual en el navegador, en Node y en Cloudflare.

```ts
import { generarTema, temaACss, PALETAS_PREDEFINIDAS } from '@sitio/tema'

const tema = generarTema({ marca: '#2e6a4f', acento: '#e2577a' })
tema.claro.primary // tokens del sistema de diseño "Tienda local", en claro…
tema.oscuro.primary // …y en oscuro
tema.ajustado // true si hubo que mover un color para que se lea: el admin lo avisa
temaACss(tema, '.app-dark') // variables CSS (:root y el selector del modo oscuro)
```

## Qué genera

| Función | Resultado |
|---|---|
| `generarEscala(hex)` | Escala 50–950 en OKLCH. Conserva el tono y desatura los extremos. |
| `generarTema({ marca, acento })` | `primary`, `primary-hover`, `on-primary`, `primary-soft`, `accent`, `on-accent`, `accent-text`, `accent-soft` y `focus-ring`, en claro y oscuro; más las escalas y qué color se ajustó. |
| `temaACss(tema, selectorOscuro)` | Variables CSS. Solo escribe valores `#rrggbb`: nunca interpola texto. |
| `contraste(a, b)`, `luminancia(hex)` | Fórmulas WCAG 2.x. |
| `PALETAS_PREDEFINIDAS` | Base, Ferretería, Florería y Dulcería. Son la semilla de la tabla `paleta_tema` (DB-047). |

**No genera** neutros ni colores de estado (`success`, `warning`, `danger`, `info`). Son fijos en el sistema de diseño para que un estado nunca se confunda con la marca.

## Contraste garantizado

El tema siempre cumple, en claro y oscuro, contra `bg`, `surface` y `surface-sunken`:

- texto encima de `primary` y `primary-hover`: ≥ 4.5:1;
- `primary` y `accent-text` como texto: ≥ 4.5:1, también sobre sus fondos `-soft`;
- `accent` como relleno: ≥ 3:1, con tinta oscura encima ≥ 4.5:1;
- `focus-ring`: ≥ 3:1.

Si el color capturado no cumple, se mueve **solo su luminosidad** (L de OKLCH) hasta cumplir; el tono no cambia. El color original queda en `tema.marca.original` / `tema.acento.original`, para el logo y los rellenos grandes.

El acento claro tiene una ventana angosta: debe ser lo bastante oscuro para destacar sobre el fondo y lo bastante claro para la tinta encima. Por eso un amarillo puro (1.7:1) sale ajustado.

## Pruebas

```bash
npm install
npm test          # 39 pruebas, incluidas 1,000 combinaciones aleatorias con semilla fija
npm run typecheck
```

La prueba de propiedades verifica todos los pares de arriba para cada combinación. Si se quita el ajuste, fallan 14 pruebas. El snapshot de las 4 paletas predefinidas avisa si un cambio al algoritmo mueve sus colores.

Los frontends guardan el CSS de la paleta Base en un archivo generado: `public-web/app/assets/css/tema-base.css` y `admin-web/src/assets/tema-base.css`. Una prueba de cada frontend lo compara con este paquete, y se regenera con `npm test -- -u`.
