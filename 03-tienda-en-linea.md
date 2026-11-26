# 03 — Tienda en línea (catálogo, carrito, pedidos y pagos)

**Estado:** borrador en definición (decisiones D-12 a D-21 en [02-decisiones.md](02-decisiones.md))
**Complementa a:** [01-requerimientos-iniciales.md](01-requerimientos-iniciales.md) (Home, secciones, footer y administradores)

**Idea en una frase:** una tienda **rápida, sin cuentas de cliente**, pensada para un negocio como una ferretería. El cliente busca, agrega al carrito, deja su nombre y teléfono, elige cómo recibir y cómo pagar, y listo. **Todo es administrable** desde el admin local, donde se ven los pedidos con su detalle, su estado de pago y su tipo de entrega.

---

## Índice

1. [¿Es viable? Sí, con dos ajustes de arquitectura](#1-es-viable)
2. [Alcance de la tienda](#2-alcance-de-la-tienda)
3. [Navegación y páginas del sitio público](#3-navegación-y-páginas-del-sitio-público)
4. [Compra como invitado: el flujo completo](#4-compra-como-invitado-el-flujo-completo)
5. [Pagos: cómo se ve reflejado un pago confirmado](#5-pagos-cómo-se-ve-reflejado-un-pago-confirmado)
6. [Inventario y "Agotado"](#6-inventario-y-agotado)
7. [Estados del pedido](#7-estados-del-pedido)
8. [Requerimientos funcionales: sitio público](#8-requerimientos-funcionales-sitio-público)
9. [Requerimientos funcionales: admin](#9-requerimientos-funcionales-admin)
10. [Reglas de negocio](#10-reglas-de-negocio)
11. [Seguridad de la tienda](#11-seguridad-de-la-tienda)
12. [Modelo de datos](#12-modelo-de-datos)
13. [Rutas y funciones](#13-rutas-y-funciones)
14. [Historias de usuario](#14-historias-de-usuario)
15. [Costos](#15-costos)
16. [Preguntas abiertas (siguiente ronda)](#16-preguntas-abiertas)

---

## 1. ¿Es viable?

**Sí.** Una tienda **sin registro de clientes** (*guest checkout*) es lo más rápido para el comprador y lo más simple de mantener. Con lo ya decidido hacen falta dos ajustes:

### Ajuste 1: el sitio público ahora también escribe (crea pedidos)

En D-05 el sitio público (Nuxt) solo leía. Ahora debe **crear pedidos** y **apartar inventario**. Para no darle permisos de escritura generales:

- El rol de BD del sitio público **sigue sin poder escribir en las tablas**.
- Solo puede **ejecutar tres funciones de PostgreSQL** muy acotadas:
  - `fn_crear_pedido`: valida, calcula precios desde la BD y aparta el inventario.
  - `fn_registrar_pago_mp`: marca un pago confirmado por Mercado Pago.
  - `fn_expirar_pedidos`: cancela pedidos vencidos y regresa el inventario.
- Aunque alguien atacara el sitio público, **no podría cambiar precios, productos ni pedidos ajenos**: solo crear pedidos válidos, igual que un cliente normal.

> **Alternativa considerada:** una API pública en ASP.NET en la nube para crear pedidos (toda la lógica en C#). Es más trabajo de hosting y costo. Se descarta en la versión 1, pero queda como camino si la lógica crece (D-13).

### Ajuste 2: los avisos de pago llegan a la nube, no a tu PC

Cuando Mercado Pago confirma un pago, **envía un aviso (webhook) a una URL pública**. Tu admin es local, así que no puede recibirlo. La solución:

```mermaid
sequenceDiagram
    actor C as Cliente
    participant N as Nuxt (Cloudflare)
    participant MP as Mercado Pago
    participant DB as PostgreSQL (Supabase)
    participant A as Admin local (tu PC)

    C->>N: Confirma pedido (tarjeta)
    N->>DB: fn_crear_pedido → folio + apartado
    N->>MP: Crea preferencia de pago (external_reference = id del pedido)
    N-->>C: Redirige al checkout de Mercado Pago
    C->>MP: Paga con tarjeta
    MP-->>C: Regresa a /pedido/{token}
    MP->>N: Webhook "payment" (firmado)
    N->>MP: Consulta el pago por su ID (no se confía en el aviso)
    N->>DB: fn_registrar_pago_mp → pedido PAGADO
    A->>DB: Consulta pedidos cada 30 s
    A-->>A: 🔔 Pedido F-000123 · PAGADO · Domicilio
```

**Resultado:** el pago queda registrado **aunque tu PC esté apagada**. Al encender el admin, ves el pedido ya como **Pagado**.

---

## 2. Alcance de la tienda

| Incluido en la versión 1 | Fuera de la versión 1 |
|---|---|
| Menú: Inicio · Productos · Carrito | Cuentas de cliente, historial de compras |
| Catálogo con **categorías + buscador** | Marcas y filtros avanzados |
| Cuadrícula: foto, nombre, descripción corta, precio, botón "Agregar" | Reseñas, productos relacionados |
| Indicador **Agotado** automático | Variantes (tallas, medidas) — ver preguntas abiertas |
| Carrito guardado en el navegador | Cupones y descuentos |
| Compra como invitado: nombre, teléfono, correo opcional | Facturación electrónica (CFDI) automática |
| Entrega en **mostrador** o **a domicilio por zona** | Rastreo del repartidor en mapa |
| Pago con **tarjeta (Mercado Pago)**, **efectivo** y **transferencia SPEI** | Pago en OXXO (Mercado Pago lo permite; fácil de activar en la versión 2) |
| **Apartado de inventario con vencimiento** | Inventario en varias sucursales |
| Página de **seguimiento del pedido sin login** + botón de WhatsApp | Correos automáticos al cliente |
| Admin: productos, categorías, existencias, zonas, pedidos, configuración de la tienda | Reportes de ventas avanzados |

---

## 3. Navegación y páginas del sitio público

**Menú superior (fijo, en todas las páginas):**

```text
┌────────────────────────────────────────────────────────────┐
│ [Logo]   Inicio   Productos        [🔍 Buscar...]   🛒 (3) │
└────────────────────────────────────────────────────────────┘
En celular:  [☰]  [Logo]                              🛒 (3)
```

| Ruta | Página | Contenido |
|---|---|---|
| `/` | Inicio | Hero, título, objetivo, secciones y footer (doc 01) |
| `/productos` | Catálogo | Categorías, buscador, orden y cuadrícula de productos. Usa la URL para el estado: `?q=martillo&categoria=herramientas&orden=precio` |
| `/productos/{slug}` | Detalle de producto | Fotos, descripción completa, precio, existencias y "Agregar". Importante para SEO: cada producto aparece en Google |
| `/carrito` | Carrito | Productos, cantidades, subtotal y "Continuar" |
| `/checkout` | Finalizar compra | Entrega → datos → pago → confirmar (en una sola página) |
| `/pedido/{token}` | Seguimiento | Folio, estado, detalle, instrucciones de pago y botón de WhatsApp. **Sin login**: el token secreto es la llave |
| `/aviso-de-privacidad` | Legal | Texto del admin (doc 01) |

**Tarjeta de producto en la cuadrícula:**

```text
┌──────────────────────┐   ┌──────────────────────┐
│      [  foto  ]      │   │  [  foto  ] AGOTADO  │
│ Martillo de uña 16oz │   │ Pinza de presión 10" │
│ Mango de fibra de... │   │ Quijada curva con... │
│ $189.00              │   │ $245.00              │
│ [ − 1 + ] [Agregar]  │   │ [   No disponible  ] │
└──────────────────────┘   └──────────────────────┘
```

---

## 4. Compra como invitado: el flujo completo

```mermaid
flowchart TD
    A[Catálogo] -->|Agregar| B[Carrito<br/>guardado en el navegador]
    B --> C[Checkout]
    C --> D{¿Cómo lo recibes?}
    D -->|Mostrador| E[Sin costo de envío<br/>dirección y horario de la tienda]
    D -->|Domicilio| F[Elige zona o colonia<br/>→ costo de envío y mínimo de compra]
    E --> G[Datos: nombre, teléfono,<br/>correo opcional, nota]
    F --> G2[Datos + dirección completa]
    G --> H{¿Cómo pagas?}
    G2 --> H
    H -->|Tarjeta| I[Mercado Pago] --> J[Pago confirmado automático]
    H -->|Efectivo| K[Paga al recoger o al repartidor]
    H -->|SPEI| L[Ve CLABE y referencia<br/>el admin confirma]
    J --> M[/pedido/token<br/>folio + estado + WhatsApp/]
    K --> M
    L --> M
```

**Detalles clave:**

- **El carrito vive en el navegador** (`localStorage`). No hace falta cuenta y sobrevive si el cliente cierra la pestaña.
- **El precio del carrito es solo informativo.** Al confirmar, el servidor **recalcula todo con los precios y existencias de la BD**. Si algo cambió, se avisa antes de crear el pedido ("El precio de X cambió" o "Solo quedan 2 de Y").
- **Una sola página de checkout** con 3 bloques (entrega, datos y pago) y un resumen fijo del total. Menos pasos, más ventas.
- **Botón de WhatsApp en la página del pedido:** abre `wa.me/<número de la tienda>` con el mensaje "Hola, hice el pedido F-000123 a nombre de Juan Pérez". Así la tienda se entera aunque el admin esté cerrado.

---

## 5. Pagos: cómo se ve reflejado un pago confirmado

| Método | Cómo se confirma | Quién lo marca como pagado | Vencimiento del apartado |
|---|---|---|---|
| **Tarjeta (Mercado Pago Checkout Pro)** | Webhook de Mercado Pago a Nuxt | **El sistema, automáticamente** | 30 min si no se completa el pago |
| **Efectivo en mostrador** | El cliente paga al recoger | **El admin**, al cobrar | 24 h (configurable) |
| **Efectivo a domicilio** | El repartidor cobra al entregar | **El admin**, al regresar el repartidor | Sin vencimiento automático; el admin lo cierra o cancela |
| **Transferencia SPEI** | El cliente transfiere a la CLABE del negocio con el **folio como concepto** y puede mandar el comprobante por WhatsApp | **El admin**, tras verlo en su banca | 24 h (configurable) |

### Reglas del webhook de Mercado Pago (para que sea confiable)

1. **Validar la firma** del aviso (encabezado `x-signature` con la clave secreta del webhook).
2. **No confiar en el contenido del aviso:** con el ID recibido, **consultar el pago a la API de Mercado Pago** con el *access token*.
3. Verificar que `status = approved`, que `external_reference` sea un pedido existente y que el **monto coincida** con el total del pedido.
4. **Idempotencia:** Mercado Pago puede mandar el mismo aviso varias veces. Si el pago ya está registrado, no se hace nada (índice único sobre el ID de pago).
5. Guardar el registro del pago (ID, método, monto, fecha, estado) aunque sea rechazado, para auditoría.
6. **Pago que llega después del vencimiento:** si el pedido ya se canceló por tiempo, se marca como **"Pagado tras vencimiento"** para que el admin decida: surtirlo si hay existencias o reembolsar desde el panel de Mercado Pago.

> **Las tarjetas nunca pasan por tus servidores:** el cliente paga en la página de Mercado Pago. Así el cumplimiento PCI (seguridad de datos de tarjetas) es responsabilidad de Mercado Pago.

### Credenciales

- El **access token** y la **clave del webhook** de Mercado Pago se guardan como **secretos de Cloudflare**, **nunca** en la BD ni en el código.
- Se usan **credenciales de prueba** en desarrollo, con tarjetas de prueba de Mercado Pago, y de producción solo en el sitio publicado.

---

## 6. Inventario y "Agotado"

**Existencias automáticas con apartado y vencimiento (D-16):**

> ⚠️ **Actualizado por D-25:** las existencias ya no son una sola por producto, sino **por almacén**, y cada sucursal vende solo de sus almacenes. El detalle está en [04 — Catálogos, sección 11](04-catalogos-empresa-sucursales.md#11-impacto-en-la-tienda-en-línea).

```mermaid
flowchart LR
    S[Existencia: 10] -->|Pedido de 3| R[Disponible: 7<br/>apartado: 3]
    R -->|Pago confirmado| V[Vendido: 3<br/>existencia: 7]
    R -->|Vence sin pago<br/>o se cancela| S2[Disponible: 10<br/>regresa]
```

- Cada producto tiene **existencia**. El pedido **descuenta al confirmarse** y, si vence o se cancela, **regresa**.
- **Disponible = 0 → "Agotado"**: el botón cambia a "No disponible" y no se puede agregar al carrito.
- **"Quedan pocas":** si quedan 5 piezas o menos (configurable), se muestra "¡Últimas 3 piezas!".
- **Sin sobreventa:** `fn_crear_pedido` bloquea las filas del producto (`SELECT … FOR UPDATE`) y valida existencias dentro de la misma transacción. Si dos clientes piden la última pieza al mismo tiempo, solo uno la obtiene y el otro ve "Ya no hay suficientes existencias de X".
- **Vencimientos:** un **Cron Trigger de Cloudflare cada 5 minutos** ejecuta `fn_expirar_pedidos()`. Ese mismo cron mantiene activo Supabase (resuelve RNF-15b del doc 01).
- **Movimientos de inventario:** cada cambio (entrada de mercancía, ajuste, venta, cancelación) queda registrado con quién, cuándo, cuánto y por qué.

---

## 7. Estados del pedido

El pedido tiene **dos estados independientes**: uno de **pago** y uno de **entrega**. Así se distingue, por ejemplo, "ya entregado pero aún no pagado" (efectivo a domicilio).

```mermaid
stateDiagram-v2
    direction LR
    state "Pago" as P {
        [*] --> Pendiente
        Pendiente --> Pagado: webhook MP / admin confirma
        Pendiente --> Vencido: pasa el tiempo límite
        Vencido --> PagadoTarde: llega pago de MP tarde
        Pagado --> Reembolsado: admin registra reembolso
    }
```

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Nuevo
    Nuevo --> EnPreparacion: admin
    EnPreparacion --> ListoParaRecoger: mostrador
    EnPreparacion --> EnCamino: domicilio
    ListoParaRecoger --> Entregado
    EnCamino --> Entregado
    Nuevo --> Cancelado
    EnPreparacion --> Cancelado
    ListoParaRecoger --> Cancelado
    Entregado --> [*]
    Cancelado --> [*]
```

| Estado de entrega | Lo que ve el cliente en `/pedido/{token}` |
|---|---|
| Nuevo | "Recibimos tu pedido" + instrucciones de pago |
| En preparación | "Estamos preparando tu pedido" |
| Listo para recoger | "Tu pedido está listo. Pasa a [dirección] en [horario]" |
| En camino | "Tu pedido va en camino" |
| Entregado | "Entregado. ¡Gracias por tu compra!" |
| Cancelado | "Pedido cancelado" + motivo |

**Cancelar** (por el admin o por vencimiento) **regresa las existencias**.

---

## 8. Requerimientos funcionales: sitio público

### Menú y catálogo

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-T01 | Menú superior fijo: logo, **Inicio**, **Productos**, buscador y carrito con contador. En celular, menú tipo hamburguesa | Alta |
| RF-T02 | Catálogo en cuadrícula: foto, nombre, descripción corta, precio y botón "Agregar" con selector de cantidad | Alta |
| RF-T03 | Filtrar por **categoría** | Alta |
| RF-T04 | **Buscador** por nombre, descripción o clave (SKU), sin importar acentos ni mayúsculas ("desarmador" encuentra "Desarmador") | Alta |
| RF-T05 | Ordenar por relevancia, precio (menor/mayor) y nombre | Media |
| RF-T06 | Paginación o "Cargar más" (24 productos por página) | Alta |
| RF-T07 | Mostrar **Agotado** y deshabilitar "Agregar" cuando el disponible sea 0 | Alta |
| RF-T08 | Mostrar "Últimas N piezas" cuando el disponible sea menor o igual al umbral | Baja |
| RF-T09 | Página de detalle de producto con hasta 5 fotos y descripción completa | Media |

### Carrito y checkout

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-T10 | Carrito en el navegador: agregar, cambiar cantidad, quitar y vaciar | Alta |
| RF-T11 | No se puede pedir más cantidad que la disponible | Alta |
| RF-T12 | Checkout en una página: **entrega** (mostrador o domicilio con zona), **datos** y **pago** | Alta |
| RF-T13 | Si es a domicilio: elegir zona, calcular el envío y validar el mínimo de compra de la zona | Alta |
| RF-T14 | Datos: nombre y teléfono (obligatorios), correo (opcional), nota (opcional). Si es a domicilio: calle y número, colonia, referencias. Casilla **"Necesito factura"** con datos fiscales (D-34) | Alta |
| RF-T15 | Elegir método de pago entre los **activos** en la configuración: tarjeta, efectivo y SPEI | Alta |
| RF-T16 | Antes de crear el pedido, el servidor **revalida precios y existencias**. Si algo cambió, muestra la diferencia y pide confirmar de nuevo | Alta |
| RF-T17 | Anti-bots (Cloudflare Turnstile) en el botón "Confirmar pedido" | Alta |
| RF-T18 | Casilla obligatoria: "Acepto el aviso de privacidad" | Alta |

### Después de la compra

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-T19 | Con tarjeta: redirigir al checkout de Mercado Pago y, al volver, mostrar el resultado en `/pedido/{token}` | Alta |
| RF-T20 | Página de seguimiento con folio, fecha, productos, totales, tipo de entrega, **estado de pago**, **estado de entrega** e instrucciones | Alta |
| RF-T21 | Con SPEI: mostrar banco, titular, CLABE (con botón copiar), monto exacto y **folio como concepto** | Alta |
| RF-T22 | Con efectivo en mostrador: mostrar dirección, horario y la fecha límite para recoger | Alta |
| RF-T23 | Botón "Enviar mi pedido por WhatsApp" con un mensaje ya escrito (folio, nombre y total) | Alta |
| RF-T24 | Con tarjeta rechazada: ofrecer "Reintentar pago" mientras el pedido no haya vencido | Media |

---

## 9. Requerimientos funcionales: admin

### Pedidos (pantalla principal de la tienda)

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-O01 | Lista de pedidos: folio, fecha y hora, cliente, teléfono, total, **método de pago**, **estado de pago**, **tipo de entrega** (mostrador/domicilio) y **estado de entrega** | Alta |
| RF-O02 | Filtros: estado de pago, estado de entrega, tipo de entrega, método de pago, rango de fechas y búsqueda por folio, nombre o teléfono | Alta |
| RF-O03 | **Actualización automática** cada 30 s, con aviso visual y sonoro de pedidos nuevos o recién pagados | Alta |
| RF-O04 | Detalle: datos del cliente, dirección y zona (si aplica), nota, productos (precio unitario al momento de la compra, cantidad, subtotal), envío, total, información del pago (ID de Mercado Pago, fecha) e **historial de cambios** con quién y cuándo | Alta |
| RF-O05 | **Marcar como pagado** (efectivo o SPEI), con método, fecha y una referencia opcional (por ejemplo, el número de rastreo SPEI) | Alta |
| RF-O06 | Cambiar el estado de entrega siguiendo el flujo permitido | Alta |
| RF-O07 | **Cancelar** un pedido con motivo obligatorio; regresa las existencias | Alta |
| RF-O08 | Atender pedidos "Pagado tras vencimiento": surtir (si hay existencias) o marcar como reembolsado | Media |
| RF-O09 | Botones rápidos: llamar y abrir WhatsApp con el cliente | Media |
| RF-O10 | Imprimir la nota del pedido (para el mostrador o el repartidor) | Media |
| RF-O11 | Resumen del día: número de pedidos, total vendido por método de pago y pedidos pendientes | Baja |

### Productos, categorías e inventario

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-C01 | CRUD de **categorías**: nombre, orden y activa/inactiva | Alta |
| RF-C02 | CRUD de **productos**: clave (SKU), nombre, descripción corta, descripción completa, precio, categoría, hasta 5 fotos (la primera es la principal) y activo/inactivo | Alta |
| RF-C03 | Un producto inactivo no aparece en el sitio, pero se conserva en los pedidos antiguos | Alta |
| RF-C04 | **Existencias:** registrar entrada de mercancía o ajuste (con motivo); ver existencia, apartado y disponible | Alta |
| RF-C05 | Historial de movimientos de inventario por producto | Media |
| RF-C06 | Lista de productos con búsqueda y filtro de "Agotados" y "Pocas existencias" | Alta |
| RF-C07 | Importar y exportar productos y existencias por **CSV/Excel** (para cargar el catálogo inicial de una ferretería) | Media |

### Configuración de la tienda

| ID | Requerimiento | Prioridad |
|---|---|---|
| RF-K01 | **Zonas de entrega:** nombre, colonias o códigos postales que cubre, costo de envío, mínimo de compra y activa/inactiva | Alta |
| RF-K02 | **Métodos de pago:** activar o desactivar tarjeta, efectivo en mostrador, efectivo a domicilio y SPEI | Alta |
| RF-K03 | **Datos para SPEI:** banco, titular y CLABE | Alta |
| RF-K04 | **Mostrador:** dirección, horario para recoger y enlace de mapa | Alta |
| RF-K05 | **Tiempos de vencimiento** por método de pago | Media |
| RF-K06 | **WhatsApp de pedidos** (puede ser distinto al del footer) | Alta |
| RF-K07 | Umbral de "pocas existencias" | Baja |
| RF-K08 | **Tienda abierta/cerrada:** interruptor que pausa nuevos pedidos (vacaciones o inventario), con un mensaje visible | Media |

---

## 10. Reglas de negocio

| ID | Regla |
|---|---|
| RN-T01 | Los precios se manejan en **MXN con IVA incluido**, con 2 decimales (`numeric(12,2)`) |
| RN-T02 | El precio de cada producto **se copia al pedido** al crearlo. Cambiar el precio después no afecta pedidos existentes |
| RN-T03 | El servidor **ignora** los precios y totales enviados por el navegador; siempre los calcula con la BD |
| RN-T04 | Disponible = existencia − apartado. No se aceptan pedidos que lo dejen negativo |
| RN-T05 | Al crear un pedido se aparta la cantidad. Al **pagar** se convierte en venta. Al **vencer o cancelar** regresa |
| RN-T06 | Vencimientos por defecto: tarjeta 30 min, efectivo en mostrador 24 h, SPEI 24 h; efectivo a domicilio sin vencimiento automático. Configurables |
| RN-T07 | Folio legible y consecutivo (`F-000123`) para hablar con el cliente, más un **token secreto** aleatorio (32+ caracteres) para la URL de seguimiento |
| RN-T08 | Teléfono del cliente: 10 dígitos. Nombre: 3 a 100 caracteres. Correo: formato válido si se captura |
| RN-T09 | Domicilio: obligatorio elegir zona activa y capturar calle con número y colonia. El subtotal debe cumplir el mínimo de la zona |
| RN-T10 | Envío = costo de la zona. Mostrador = $0 |
| RN-T11 | Cantidad por producto: de 1 a 999 y nunca más que el disponible |
| RN-T12 | Un pago de Mercado Pago solo cuenta si está **aprobado**, corresponde al pedido y el **monto coincide** |
| RN-T13 | Cada pago de Mercado Pago se registra **una sola vez** (ID de pago único) |
| RN-T14 | Solo el admin puede marcar como pagados los pedidos en efectivo o SPEI |
| RN-T15 | Un pedido entregado o cancelado ya no cambia de estado de entrega |
| RN-T16 | Cancelar exige motivo. Si el pedido estaba pagado con tarjeta, el reembolso se hace en el panel de Mercado Pago y se registra en el admin |
| RN-T17 | Con la tienda **cerrada**, el catálogo se ve pero no se pueden crear pedidos |
| RN-T18 | Máximo 5 pedidos por teléfono en 1 hora y límite de peticiones por IP (anti-abuso) |
| RN-T19 | Los productos **no se eliminan** si aparecen en algún pedido; solo se desactivan |

---

## 11. Seguridad de la tienda

| Riesgo | Control |
|---|---|
| Alguien manipula el precio en el navegador | El servidor recalcula todo (RN-T03) |
| Bots que crean pedidos falsos y bloquean inventario | Turnstile + límite de pedidos (RN-T18) + vencimiento de apartados |
| Aviso de pago falso | Validar la firma del webhook y **consultar el pago a la API** de Mercado Pago |
| Ver pedidos de otros | El seguimiento usa un **token aleatorio** largo, no el folio. Sin listados públicos |
| Fuga de credenciales de Mercado Pago | Solo en secretos de Cloudflare; nunca en la BD, el navegador ni el repositorio |
| El sitio público escribe donde no debe | Su rol de BD solo ejecuta 3 funciones (`SECURITY DEFINER`, con `search_path` fijo) y lee vistas públicas |
| Datos personales de clientes | Aviso de privacidad aceptado, HTTPS, mínimo de datos y política de retención (por ejemplo, anonimizar los datos de contacto después de 2 años) |
| Datos de tarjeta | Nunca tocan tus servidores (Checkout Pro de Mercado Pago) |

---

## 12. Modelo de datos

```mermaid
erDiagram
    CATEGORY ||--o{ PRODUCT : agrupa
    PRODUCT ||--o{ PRODUCT_IMAGE : tiene
    PRODUCT ||--o{ INVENTORY_MOVEMENT : registra
    PRODUCT ||--o{ ORDER_ITEM : "se vende en"
    DELIVERY_ZONE ||--o{ CUSTOMER_ORDER : "entrega en"
    CUSTOMER_ORDER ||--|{ ORDER_ITEM : contiene
    CUSTOMER_ORDER ||--o{ PAYMENT : recibe
    CUSTOMER_ORDER ||--o{ ORDER_STATUS_HISTORY : registra

    CATEGORY {
        uuid id PK
        varchar name
        varchar slug "único"
        int sort_order
        boolean is_active
    }
    %% ⚠️ PRODUCT y CATEGORY actualizados en 06-catalogo-productos.md (D-37..D-39); stock/reserved pasan a EXISTENCIA (D-25)
    PRODUCT {
        uuid id PK
        uuid category_id FK
        varchar sku "único"
        varchar name
        varchar slug "único"
        varchar short_description "máx. 160"
        text description
        numeric price "12,2 con IVA"
        int stock "existencia"
        int reserved "apartado"
        boolean is_active
        tsvector search_vector "búsqueda sin acentos"
        timestamptz updated_at
        uuid updated_by FK
    }
    PRODUCT_IMAGE {
        uuid id PK
        uuid product_id FK
        varchar image_key
        varchar alt_text
        int sort_order
    }
    INVENTORY_MOVEMENT {
        uuid id PK
        uuid product_id FK
        varchar type "entrada | ajuste | apartado | venta | liberacion"
        int quantity "+/-"
        varchar reason
        uuid order_id FK "si aplica"
        uuid created_by FK "admin o null si es el sistema"
        timestamptz created_at
    }
    DELIVERY_ZONE {
        uuid id PK
        varchar name
        text coverage "colonias / CP"
        numeric shipping_cost
        numeric min_order
        boolean is_active
    }
    CUSTOMER_ORDER {
        uuid id PK
        bigint folio "consecutivo"
        varchar tracking_token "único, aleatorio"
        varchar customer_name
        varchar customer_phone
        varchar customer_email "opcional"
        text notes
        varchar delivery_type "pickup | delivery"
        uuid delivery_zone_id FK
        text delivery_address
        varchar payment_method "card | cash | spei"
        varchar payment_status "pending | paid | expired | paid_late | refunded"
        varchar fulfillment_status "new | preparing | ready | on_the_way | delivered | cancelled"
        numeric subtotal
        numeric shipping
        numeric total
        timestamptz expires_at
        timestamptz created_at
        timestamptz paid_at
    }
    ORDER_ITEM {
        uuid id PK
        uuid order_id FK
        uuid product_id FK
        varchar product_name "copia"
        varchar sku "copia"
        numeric unit_price "copia"
        int quantity
        numeric line_total
    }
    PAYMENT {
        uuid id PK
        uuid order_id FK
        varchar provider "mercadopago | manual"
        varchar provider_payment_id "único si es MP"
        varchar method "card | cash | spei"
        varchar status
        numeric amount
        varchar reference "rastreo SPEI, etc."
        jsonb raw "respuesta de MP"
        uuid registered_by FK "admin si es manual"
        timestamptz created_at
    }
    ORDER_STATUS_HISTORY {
        uuid id PK
        uuid order_id FK
        varchar field "payment | fulfillment"
        varchar from_status
        varchar to_status
        varchar reason
        uuid changed_by FK "null = sistema"
        timestamptz created_at
    }
```

**Además:** `store_settings` (registro único) con los métodos de pago activos, datos SPEI, dirección del mostrador, horario, vencimientos, WhatsApp de pedidos, umbral de pocas existencias y tienda abierta/cerrada.

**Notas:**
- `CHECK (reserved >= 0 AND reserved <= stock)` garantiza que nunca se aparte más de lo que hay.
- Búsqueda: `search_vector` con la extensión `unaccent` y un índice GIN. Para encontrar palabras parecidas o mal escritas se puede sumar `pg_trgm`.
- Los productos y categorías se leen por **vistas públicas** (`v_public_products`, `v_public_categories`) que excluyen los inactivos y exponen el **disponible**, no la existencia exacta.

---

## 13. Rutas y funciones

### Sitio público (Nuxt `server/api`)

| Método | Ruta | Qué hace |
|---|---|---|
| GET | `/api/categories` | Categorías activas |
| GET | `/api/products?q=&categoria=&orden=&pagina=` | Catálogo paginado con disponible |
| GET | `/api/products/{slug}` | Detalle |
| POST | `/api/cart/validate` | Revalida precios y existencias del carrito |
| GET | `/api/delivery-zones` | Zonas activas con costo y mínimo |
| POST | `/api/orders` | Valida Turnstile → `fn_crear_pedido` → con tarjeta, crea la preferencia de Mercado Pago y devuelve la URL de pago |
| GET | `/api/orders/{token}` | Estado y detalle para la página de seguimiento |
| POST | `/api/orders/{token}/retry-payment` | Nueva preferencia de Mercado Pago si no ha vencido |
| POST | `/api/webhooks/mercadopago` | Recibe avisos → valida firma → consulta pago → `fn_registrar_pago_mp` |
| (cron) | Cada 5 min | `fn_expirar_pedidos()` |

### Funciones de PostgreSQL (lo único que el sitio público puede ejecutar)

| Función | Entrada | Hace |
|---|---|---|
| `fn_crear_pedido(jsonb)` | Productos y cantidades, entrega, zona, datos del cliente y método de pago | En una transacción: bloquea productos, valida activos y disponibles, calcula precios, envío y total, valida el mínimo de la zona, inserta pedido y partidas, aparta inventario, fija `expires_at` y devuelve `{folio, token, total}` |
| `fn_registrar_pago_mp(...)` | ID de pago, ID de pedido, monto, estado y JSON crudo | Idempotente: registra el pago. Si está aprobado y el monto coincide, pone el pedido como pagado (o "pagado tras vencimiento") y convierte el apartado en venta |
| `fn_expirar_pedidos()` | — | Marca como vencidos los pedidos pendientes con `expires_at` pasado y libera su inventario |

### Admin (ASP.NET, `/api/admin`)

CRUD de `categories`, `products` (+ imágenes, + `stock-movements`), `delivery-zones` y `store-settings`, más:

| Método | Ruta | Acción |
|---|---|---|
| GET | `/orders?filtros…` | Lista con filtros |
| GET | `/orders/changes?since=` | Pedidos nuevos o cambiados desde la última consulta (para la actualización automática) |
| GET | `/orders/{id}` | Detalle |
| POST | `/orders/{id}/payments` | Registrar pago manual (efectivo/SPEI) |
| PUT | `/orders/{id}/fulfillment` | Cambiar el estado de entrega |
| POST | `/orders/{id}/cancel` | Cancelar con motivo (libera inventario) |
| POST | `/orders/{id}/refund` | Registrar reembolso |
| POST | `/products/import` | Importar CSV/Excel |

> **Lógica en dos lugares:** la creación de pedidos vive en una función de PostgreSQL, y la gestión de pedidos en ASP.NET. Para que no se contradigan, **la BD es la autoridad del inventario**: las restricciones `CHECK` y los movimientos se aplican igual venga el cambio de donde venga. Las funciones se versionan como migraciones de EF Core (SQL en `migrationBuilder.Sql`).

---

## 14. Historias de usuario

**HU-T01: Comprar rápido sin cuenta**
Como cliente, quiero comprar sin registrarme, para terminar en menos de 2 minutos.

- **CA1:** *Dado* que tengo 3 productos en el carrito, *cuando* elijo "Recoger en mostrador", escribo nombre y teléfono, elijo "Efectivo" y confirmo, *entonces* veo el folio, el total, la dirección y el horario de la tienda, y la fecha límite para recoger.
- **CA2:** *Dado* que en ningún momento creé cuenta ni contraseña, *cuando* abro el enlace de seguimiento desde mi celular, *entonces* veo el estado de mi pedido.

**HU-T02: Pagar con tarjeta y que se refleje solo**
Como cliente, quiero pagar con tarjeta y que la tienda vea el pago sin mandar comprobantes.

- **CA1:** *Dado* que pago con una tarjeta aprobada en Mercado Pago, *cuando* regreso al sitio, *entonces* mi pedido aparece como **Pagado** en menos de 1 minuto.
- **CA2:** *Dado* que el admin está abierto, *cuando* se confirma mi pago, *entonces* en su lista aparece mi pedido como **Pagado** con aviso sonoro en un máximo de 30 s.
- **CA3:** *Dado* que mi tarjeta es rechazada, *cuando* regreso al sitio, *entonces* veo "Pago rechazado" y un botón "Reintentar pago".

**HU-T03: No vender lo que no hay**
Como dueño de la ferretería, quiero que un producto sin existencias aparezca como agotado, para no quedar mal con el cliente.

- **CA1:** *Dado* que un producto tiene disponible 0, *cuando* un cliente ve el catálogo, *entonces* ve "Agotado" y no puede agregarlo.
- **CA2:** *Dado* que quedan 1 pieza y dos clientes confirman al mismo tiempo, *cuando* se procesan, *entonces* solo uno crea el pedido y el otro ve "Ya no hay suficientes existencias".
- **CA3:** *Dado* que un pedido en efectivo vence a las 24 h sin recogerse, *cuando* corre el proceso de vencimientos, *entonces* el pedido pasa a **Vencido** y las piezas vuelven a estar disponibles.

**HU-T04: Atender pedidos en el admin local**
Como encargado del mostrador, quiero ver los pedidos con su estado de pago y tipo de entrega, para saber qué preparar primero.

- **CA1:** *Dado* que hay pedidos de hoy, *cuando* abro "Pedidos", *entonces* veo folio, hora, cliente, total, **Pagado/Pendiente**, **Mostrador/Domicilio** y estado de entrega, con los más recientes arriba.
- **CA2:** *Dado* que un cliente paga en efectivo en el mostrador, *cuando* presiono "Marcar como pagado" y confirmo, *entonces* el pedido queda **Pagado**, se registra quién lo cobró y el cliente lo ve en su seguimiento.
- **CA3:** *Dado* que cancelo un pedido con el motivo "Cliente no recogió", *cuando* confirmo, *entonces* las piezas regresan al inventario y queda en el historial quién y por qué.

**HU-T05: Entrega a domicilio por zona**
Como cliente, quiero saber cuánto cuesta el envío a mi colonia antes de confirmar.

- **CA1:** *Dado* que elijo "A domicilio" y la zona "Centro" (envío $50, mínimo $300), *cuando* mi subtotal es $250, *entonces* veo "El mínimo para tu zona es $300" y no puedo confirmar.
- **CA2:** *Dado* que mi subtotal es $450, *cuando* elijo la zona "Centro", *entonces* el total se actualiza a $500.

---

## 15. Costos

| Concepto | Costo |
|---|---|
| Nuxt en Cloudflare (sitio + rutas + cron) | $0 en el plan gratis (vigila el límite de peticiones diarias de Workers si el tráfico crece) |
| Supabase (BD) | $0 en el plan gratis; Pro ~$25 USD/mes si crece o para evitar pausas y tener respaldos |
| Cloudflare R2 (fotos de productos) | $0 hasta ~10 GB |
| Turnstile | $0 |
| **Mercado Pago** | **Comisión por venta con tarjeta** (aprox. 3–4 % + IVA según el plazo de liberación del dinero). Sin mensualidad. Consulta la tarifa vigente |
| Efectivo y SPEI a la cuenta del negocio | $0 en comisiones de la tienda (las de tu banco aparte) |
| Dominio | ~$10–35 USD/año |

---

## 16. Preguntas abiertas

Las decisiones siguientes quedaron cerradas por la recomendación consolidada (`07-requerimientos-cerrados.md`). Cualquier cambio posterior debe registrarse en `02-decisiones.md`.

| # | Decisión corregida | Recomendación |
|---|---|---|
| PT-01 | Unidades de venta | Implementar unidades administrables con decimales, mínimo e incremento (D-40). Conversiones quedan fuera. |
| PT-02 | Variantes | Usar productos separados por medida o presentación; variantes complejas quedan fuera (D-47). |
| PT-03 | Catálogo inicial/POS | Importar desde Excel/CSV y registrar toda operación física en una sola fuente de inventario (D-46). |
| PT-04 | Inventario físico | La tienda y el mostrador usan la misma existencia por sucursal y almacén (D-46). |
| PT-05 | Aviso de pedidos nuevos | Admin muestra actualización/sonido; WhatsApp o Telegram se agrega como canal secundario, no como fuente de verdad. |
| PT-06 | Límite efectivo a domicilio | Sin límite fijo en el núcleo; configurar máximo por sucursal antes de producción. |
| PT-07 | Horarios de pedido | Agregar horario por sucursal y bloquear pedidos fuera de horario, con confirmación antes de implementar. |
| PT-08 | Menú público | Fijo: Inicio, Productos y Carrito (D-48). |
| PT-09 | Factura | Casilla “Necesito factura”; datos fiscales por cliente sin timbrado automático (D-45). |
| PT-10 | Devoluciones/cambios | Política administrable fuera del flujo inicial; publicar junto al aviso de privacidad antes de producción. |
