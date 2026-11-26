# Sitio público (Nuxt SSR)

38 tareas · 72.8 h estimadas

| ID | Tarea | Tamaño | Tiempo | Riesgo | Hito | Ola | Depende de |
|---|---|---|---|---|---|---|---|
| [PUB-001](PUB-001.md) | Conexión a PostgreSQL por pooler con rol público | XS | 1h | HIGH | M2 | 5 | INF-007, DB-003 |
| [PUB-002](PUB-002.md) | Ruta /api/page con caché SWR de 5 minutos | XS | 1h | LOW | M2 | 7 | PUB-001, DB-007 |
| [PUB-003](PUB-003.md) | Layout, encabezado con menú e identidad visual | S | 3h | LOW | M2 | 3 | INF-007 |
| [PUB-004](PUB-004.md) | Home: hero, título y objetivo | XS | 1.5h | LOW | M2 | 8 | PUB-002, PUB-003 |
| [PUB-005](PUB-005.md) | Componente de imagen responsiva (srcset, lazy) y lightbox | S | 2h | LOW | M2 | 4 | PUB-003 |
| [PUB-006](PUB-006.md) | Sección con diseño cuadrícula | XS | 1h | LOW | M2 | 9 | PUB-005, PUB-004 |
| [PUB-007](PUB-007.md) | Sección con diseño carrusel | S | 2h | LOW | M2 | 9 | PUB-005, PUB-004 |
| [PUB-008](PUB-008.md) | Sección con diseño imagen + texto alternado | XS | 1h | LOW | M2 | 9 | PUB-005, PUB-004 |
| [PUB-009](PUB-009.md) | Footer dinámico | S | 2h | LOW | M2 | 8 | PUB-002, PUB-003 |
| [PUB-010](PUB-010.md) | Página de aviso de privacidad | XS | 45m | LOW | M2 | 9 | PUB-009 |
| [PUB-011](PUB-011.md) | SEO: meta, Open Graph y JSON-LD LocalBusiness | S | 2h | LOW | M2 | 9 | PUB-004, PUB-009 |
| [PUB-012](PUB-012.md) | Página de error amigable cuando la API falla | XS | 1h | LOW | M2 | 8 | PUB-002 |
| [PUB-013](PUB-013.md) | Rutas de lectura de tienda: sucursales, categorías, zonas y configuración | S | 2h | MEDIUM | M5 | 11 | PUB-001, DB-034 |
| [PUB-014](PUB-014.md) | Ruta de catálogo con búsqueda, orden y paginación | S | 3h | MEDIUM | M5 | 12 | PUB-013 |
| [PUB-015](PUB-015.md) | Ruta de detalle de producto | XS | 1h | LOW | M5 | 12 | PUB-013 |
| [PUB-016](PUB-016.md) | Selector de sucursal y persistencia en el navegador | S | 2h | MEDIUM | M5 | 12 | PUB-013, PUB-003 |
| [PUB-017](PUB-017.md) | Encabezado con sucursal y estado tienda abierta/cerrada | XS | 1h | LOW | M5 | 13 | PUB-016 |
| [PUB-018](PUB-018.md) | Catálogo: cuadrícula, categorías, buscador, orden y 'cargar más' | S | 3h | LOW | M5 | 13 | PUB-014, PUB-016 |
| [PUB-019](PUB-019.md) | Tarjeta de producto: disponibilidad, Agotado y precio por unidad | XS | 1.5h | LOW | M5 | 14 | PUB-018 |
| [PUB-020](PUB-020.md) | Página de detalle de producto | S | 2h | LOW | M5 | 15 | PUB-015, PUB-019 |
| [PUB-021](PUB-021.md) | Stepper de cantidad con decimales, mínimo e incremento | S | 2h | MEDIUM | M5 | 4 | PUB-003 |
| [PUB-022](PUB-022.md) | Store de carrito con persistencia y sucursal | S | 2h | MEDIUM | M5 | 13 | PUB-016, PUB-021 |
| [PUB-023](PUB-023.md) | Ruta /api/cart/validate y UI de diferencias | S | 3h | HIGH | M5 | 14 | PUB-022, PUB-013 |
| [PUB-024](PUB-024.md) | Cambio de sucursal con carrito: conservar compatibles o vaciar | S | 2h | MEDIUM | M5 | 15 | PUB-023 |
| [PUB-025](PUB-025.md) | Página de carrito | S | 2h | LOW | M5 | 15 | PUB-023 |
| [PUB-026](PUB-026.md) | Checkout paso 1: Entrega (mostrador o domicilio con zona) | S | 2h | LOW | M5 | 16 | PUB-025 |
| [PUB-027](PUB-027.md) | Checkout paso 2: Datos de contacto y dirección | S | 3h | LOW | M5 | 17 | PUB-026, PUB-034 |
| [PUB-028](PUB-028.md) | Checkout: casilla 'Necesito factura' con datos fiscales | S | 2h | LOW | M5 | 18 | PUB-027 |
| [PUB-029](PUB-029.md) | Checkout paso 3 y 4: Pago y Confirmación con Turnstile y privacidad | S | 3h | MEDIUM | M5 | 19 | PUB-028, INT-006 |
| [PUB-030](PUB-030.md) | Ruta POST /api/orders | S | 3h | CRITICAL | M5 | 17 | DB-044, INT-006, PUB-013 |
| [PUB-031](PUB-031.md) | Manejo de errores del checkout (stock, tienda cerrada, límite) | XS | 1.5h | LOW | M5 | 20 | PUB-029, PUB-030 |
| [PUB-032](PUB-032.md) | Ruta y página de seguimiento /pedido/{token} | S | 3h | HIGH | M5 | 17 | DB-044, PUB-003 |
| [PUB-033](PUB-033.md) | Instrucciones por método y botón WhatsApp | S | 2h | LOW | M5 | 18 | PUB-032 |
| [PUB-034](PUB-034.md) | Ruta de colonias por código postal | XS | 1h | LOW | M5 | 6 | PUB-001, DB-010 |
| [PUB-035](PUB-035.md) | Reintentar pago con tarjeta | XS | 1.5h | MEDIUM | M6 | 18 | PUB-032, INT-002, DB-042 |
| [PUB-036](PUB-036.md) | Cron cada 5 minutos: expirar pedidos y mantener activo Supabase | S | 2h | HIGH | M4 | 14 | DB-043, PUB-001 |
| [PUB-037](PUB-037.md) | Ruta /tema.css generada desde la BD con caché de 5 minutos | S | 2h | MEDIUM | M2 | 7 | PUB-001, DB-048, INF-020 |
| [PUB-038](PUB-038.md) | Menú de categorías en el encabezado (administrable) | S | 2h | LOW | M5 | 12 | PUB-003, PUB-013 |
