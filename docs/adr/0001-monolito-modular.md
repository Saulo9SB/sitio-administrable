# ADR-001: Monolito modular .NET + Nuxt + PostgreSQL

| Campo | Valor |
|---|---|
| Estado | Aceptada |
| Fecha | 2026-11-25 |
| Relacionadas | D-01, D-03, D-05, D-13, D-50 ([02-decisiones.md](../../02-decisiones.md)); [análisis 03 §4](../../analisis/03-revision-arquitectura.md) |

## Contexto

Es un sitio para un comercio local (ferretería, florería, dulcería…), con dos partes:

- una administración que usan pocas personas a la vez;
- un sitio público con tienda en línea y pedidos sin cuenta.

**Volumen.** Es bajo: cientos o miles de productos y decenas de pedidos al día.

**Equipo.** Es pequeño y el presupuesto de hosting es mínimo, con planes gratuitos o de pocos dólares.

**Lo que no puede fallar.** El inventario (no vender lo que no hay) y los pagos, que deben ser idempotentes.

**Qué pedía decidir el análisis de arquitectura.** Si convenía separar servicios (inventario, pedidos, clientes), usar colas o CQRS, o mantener una sola aplicación.

## Decisión

**Monolito modular** en tres piezas, con PostgreSQL como única fuente de verdad:

```mermaid
flowchart LR
    A[admin-web<br/>Vue 3 + PrimeVue] -->|cookie de sesión| B[AdminApi<br/>ASP.NET Core 10]
    B -->|EF Core · rol_admin_api| D[(PostgreSQL)]
    P[public-web<br/>Nuxt SSR en Cloudflare] -->|postgres.js · rol_public<br/>vistas y funciones| D
    B --> R[(R2: imágenes)]
    P --> R
```

1. **AdminApi (ASP.NET Core 10).** Es una sola aplicación con capas: Domain ← Application ← Infrastructure ← AdminApi. Las reglas de dependencia se prueban con NetArchTest. Los módulos (contenido, catálogos, empresa, inventario, pedidos) son carpetas y grupos de endpoints, no servicios.
2. **Sitio público (Nuxt SSR).** Tiene SSR por SEO y vistas previas en redes (D-03). Lee la BD con sus rutas `/server/api` usando un rol de solo lectura sobre vistas públicas, y crea pedidos con funciones de PostgreSQL (D-05, D-13). No llama a la AdminApi.
3. **PostgreSQL** es la autoridad de los datos.
   - Las reglas críticas viven también en la BD: `CHECK`, índices únicos, triggers con nombre de restricción y funciones `SECURITY DEFINER` para pedidos e inventario.
   - Así, la API, el sitio y cualquier edición directa cumplen las mismas reglas.
   - Las migraciones de EF Core son la única fuente del esquema.

## Alternativas descartadas

| Alternativa | Por qué no |
|---|---|
| Microservicios (inventario, pedidos, clientes) | Un pedido toca inventario, cliente y pago en **una** transacción. Separarlos obliga a sagas y consistencia eventual para un volumen que no lo necesita, y multiplica despliegues y costos |
| CQRS / event sourcing | No hay carga de lectura ni requisitos de auditoría que lo justifiquen; `audit_log` y `movimiento_inventario` dan la trazabilidad necesaria |
| Event bus o colas distribuidas | Ni Cloudflare ni Supabase exigen desacoplar todavía. Los vencimientos de apartados se resuelven con un cron que llama a una función |
| Redis como caché | La caché de 5 minutos de las páginas públicas alcanza. Se reconsidera solo con carga demostrada |
| Sitio público que llame a la AdminApi | Exponer la API administrativa a internet aumenta la superficie de ataque. La BD con roles mínimos es más simple y más segura |

## Consecuencias

**Positivas**

- **Despliegue y pruebas simples.** Una API, un sitio y una base; las pruebas de integración corren contra PostgreSQL real.
- **Transacciones locales.** Inventario y pedidos no pueden quedar inconsistentes.
- **Reglas en la base de datos.** Al estar en PostgreSQL, ninguna puerta trasera las salta.

**Negativas y mitigaciones**

- **La lógica queda repartida** entre C# y SQL (triggers y funciones).
  - *Mitigación:* toda regla de BD tiene nombre de restricción, prueba de integración y documentación en `backend/README.md`. Las funciones se versionan como migraciones.
- **Dos clientes de BD** (EF Core y postgres.js) con roles distintos.
  - *Mitigación:* privilegios mínimos por rol (DB-003), probados con `SET ROLE`.
- **Escalar por partes no es posible.**
  - *Mitigación:* el monolito es **modular**. Si algún módulo llegara a necesitarlo, se puede extraer siguiendo sus límites de carpeta.

## Cuándo revisar esta decisión

- Varios negocios en la misma instalación (multi-cliente, hoy descartado por D-04).
- Carga sostenida que el plan de base de datos no soporte.
- Un equipo que crezca a varios grupos que necesiten desplegar por separado.
