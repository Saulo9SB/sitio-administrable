# 06 — Catálogo de productos y categorías

> **Estado:** borrador en definición · **Fecha:** 2026-11-23
> **Dónde vive:** se administra en el **admin**; los productos **publicados** se muestran en la tienda ([03](03-tienda-en-linea.md)).
> **Relación:** las existencias son por almacén y sucursal ([04](04-catalogos-empresa-sucursales.md#11-impacto-en-la-tienda-en-línea)); el precio es el mismo en todas las sucursales (D-30).

## Índice

1. [Resumen](#1-resumen)
2. [Alta rápida: imagen y nombre](#2-alta-rápida-imagen-y-nombre)
3. [Campos del producto](#3-campos-del-producto)
4. [Estados del producto](#4-estados-del-producto)
5. [Categorías con datos SAT sugeridos](#5-categorías-con-datos-sat-sugeridos)
   - [5.1 Catálogo Unidades de medida](#51-catálogo-unidades-de-medida)
6. [Códigos: SKU automático y código de barras](#6-códigos-sku-automático-y-código-de-barras)
7. [Requerimientos funcionales](#7-requerimientos-funcionales)
8. [Reglas de negocio](#8-reglas-de-negocio)
9. [Modelo de datos](#9-modelo-de-datos)
10. [Endpoints del admin](#10-endpoints-del-admin)
11. [Pantallas del admin](#11-pantallas-del-admin)
12. [Preguntas abiertas](#12-preguntas-abiertas)

---

## 1. Resumen

- **Alta rápida:** un producto se da de alta solo con **imagen y nombre** y queda como **Borrador** (D-37).
- **No aparece en la tienda** hasta que tiene todo lo necesario para venderse y facturarse: precio, categoría y datos SAT. Entonces se puede **Publicar**.
- **Datos SAT por categoría:** cada categoría trae la clave de producto/servicio, la unidad y el IVA sugeridos; al elegir la categoría se copian al producto, que puede cambiarlos (D-38).
- **Unidades de medida:** catálogo administrable (pieza, metro, kilo, caja…). Cada unidad trae su **clave SAT** y dice si **acepta decimales** (granel) (D-40).
- **Códigos:** el sistema asigna un **SKU automático** (`P-000123`); el **código de barras** es opcional y sirve para buscar con lector en mostrador (D-39).

```mermaid
flowchart LR
    A["📷 Imagen + nombre"] --> B["📝 Borrador"]
    B --> C["Completar: precio, categoría,<br/>datos SAT (sugeridos por categoría)"]
    C --> D{"¿Completo?"}
    D -- No --> B
    D -- Sí --> E["✅ Publicado<br/>visible en la tienda"]
    E --> F["⏸ Inactivo"]
    F --> E
```

---

## 2. Alta rápida: imagen y nombre

Pensada para dar de alta muchos productos rápido (por ejemplo, tomando fotos en el mostrador) y completar después.

```text
┌ Nuevo producto ──────────────────────────────────────┐
│  ┌──────────────┐                                     │
│  │  📷 Arrastra  │   Nombre* [Martillo de uña 16 oz_] │
│  │  o toma foto │                                     │
│  └──────────────┘                                     │
│                         [Cancelar]  [Guardar borrador] │
└───────────────────────────────────────────────────────┘
```

- Al guardar se asigna el **SKU** y el producto queda en **Borrador**.
- La imagen se optimiza al subirla, igual que las de las secciones (RF-I01..05): WebP, tamaños para cuadrícula y detalle.
- La lista de productos tiene un filtro **"Borradores por completar"** que muestra qué le falta a cada uno.

---

## 3. Campos del producto

### Obligatorios para el alta (borrador)

| Campo | Tipo | Validación | Ejemplo |
|---|---|---|---|
| **Imagen principal** | archivo | JPG, PNG o WebP, máx. 10 MB, mín. 600 × 600 px | martillo.jpg |
| **Nombre** | texto (máx. 120) | Único entre productos activos (sin importar mayúsculas ni acentos) | Martillo de uña 16 oz |

### Obligatorios para publicar

| Campo | Tipo | Validación | Ejemplo |
|---|---|---|---|
| **Categoría** | lista | Categoría activa | Herramienta manual |
| **Precio** | moneda | Mayor a 0, **con IVA incluido** (como lo ve el cliente) | $189.00 |
| **Clave producto/servicio SAT** | lista (SAT `c_ClaveProdServ`) | Sugerida por la categoría | 27111600 |
| **Unidad de medida** | lista (catálogo [5.1](#51-catálogo-unidades-de-medida)) | Unidad activa; sugerida por la categoría. Su clave SAT se usa en la factura | Pieza (pza) |
| **Objeto de impuesto** | lista (SAT `c_ObjetoImp`) | Sugerido por la categoría | 02 — Sí objeto de impuesto |
| **Tasa de IVA** | lista | 16 %, 8 % (región fronteriza), 0 % o exento | 16 % |

### Opcionales

| Campo | Tipo | Validación | Ejemplo |
|---|---|---|---|
| **Código de barras** | texto (8 a 14) | Solo dígitos, dígito verificador válido (EAN-8, EAN-13, UPC-A), único | 7501234567890 |
| **Descripción corta** | texto (máx. 160) | Se muestra en la cuadrícula | Cabeza forjada, mango de fibra de vidrio |
| **Descripción** | texto largo | Se muestra en el detalle | — |
| **Imágenes adicionales** | archivos | Hasta 4 más (5 en total), ordenables, con texto alternativo | — |

### Automáticos

| Campo | Cómo se llena |
|---|---|
| **SKU** | El sistema asigna `P-000001`, `P-000002`… al crear; no se edita |
| **Slug** | Del nombre (`martillo-de-una-16-oz`), para la URL de la tienda; se puede editar |
| **Precio sin IVA** | Se calcula para la factura: `precio / (1 + tasa)`, redondeado a 6 decimales |
| **Existencias** | Por almacén, en la pestaña Inventario ([04](04-catalogos-empresa-sucursales.md)) |
| **Auditoría** | Quién y cuándo creó y modificó (D-11) |

> ⚠️ **Verificar** contra el catálogo vigente del SAT las claves de ejemplo y las de las categorías antes de cargarlas. La clave `01010101` ("No existe en el catálogo") **no** debe usarse en productos; el SAT la reserva para casos como la factura global.

---

## 4. Estados del producto

```mermaid
stateDiagram-v2
    [*] --> Borrador : alta con imagen + nombre
    Borrador --> Publicado : Publicar (solo si está completo)
    Publicado --> Inactivo : Desactivar
    Inactivo --> Publicado : Reactivar
    Borrador --> Inactivo : Descartar
    Publicado --> Borrador : se borra un dato obligatorio (bloqueado, ver RN-PR04)
```

| Estado | ¿Se ve en la tienda? | ¿Se puede vender en mostrador? | ¿Se puede facturar? |
|---|---|---|---|
| **Borrador** | No | No | No |
| **Publicado** | Sí | Sí | Sí |
| **Inactivo** | No | No | Solo pedidos anteriores |

Al intentar publicar un borrador incompleto, el admin ve una lista de lo que falta:

```text
No se puede publicar "Martillo de uña 16 oz". Le falta:
  ✗ Precio
  ✗ Clave producto/servicio SAT   (elige una categoría para sugerirla)
```

---

## 5. Categorías con datos SAT sugeridos

Las categorías ya existían para la tienda (D-19). Ahora además llevan los **datos SAT sugeridos** para sus productos.

| Campo | Tipo | Obligatorio | Ejemplo |
|---|---|---|---|
| **Nombre** | texto (máx. 80) | Sí | Tornillería |
| **Slug** | texto | Automático | `tornilleria` |
| **Imagen** | archivo | No | Para el menú de categorías |
| **Orden** | entero | Sí | 3 |
| **Clave producto/servicio SAT sugerida** | lista | No | 31161500 — Tornillos |
| **Unidad de medida sugerida** | lista | No | Pieza (pza) |
| **Objeto de impuesto sugerido** | lista | No | 02 |
| **Tasa de IVA sugerida** | lista | No | 16 % |
| **Estatus** | lista | Sí | Activa / Inactiva |

**Cómo se aplican las sugerencias:**

- Al **elegir la categoría** en un producto, sus datos SAT se **copian** a los campos que estén vacíos. Los que ya tienen valor no se tocan.
- El producto puede **cambiarlos**; no queda ligado a la categoría.
- Si el admin cambia los datos SAT de una categoría, el sistema pregunta: *"¿Aplicar a los N productos que tienen el valor anterior?"*. Así se corrige en bloque sin pisar los que se cambiaron a mano.

### 5.1 Catálogo Unidades de medida

Catálogo **administrable** con las unidades en que vende la tienda (D-40). Cada unidad tiene su **nombre para el cliente** y su **clave SAT** para la factura. Así el producto solo elige "Metro" y ya sabe que factura con `MTR` y que acepta 2.5.

| Campo | Tipo | Obligatorio | Validación | Ejemplo |
|---|---|---|---|---|
| **Clave** | texto (máx. 10) | Sí | Mayúsculas, única | `MT` |
| **Nombre** | texto (máx. 50) | Sí | Único | Metro |
| **Abreviatura** | texto (máx. 10) | Sí | Lo que ve el cliente junto al precio | m |
| **Nombre en plural** | texto (máx. 50) | No | Para "3 metros"; si está vacío se usa el nombre | Metros |
| **Clave unidad SAT** | lista (SAT `c_ClaveUnidad`) | Sí | Buscable por clave o nombre | MTR — Metro |
| **Acepta decimales** | sí/no | Sí | **Sí** = se vende a granel (2.5 m) | Sí |
| **Decimales** | entero 0 a 3 | Sí | 0 si no acepta decimales | 2 |
| **Cantidad mínima** | número | Sí | Mayor a 0; lo mínimo que se puede pedir | 0.5 |
| **Incremento** | número | Sí | El carrito sube y baja de este en este | 0.5 |
| **Estatus** | lista | Sí | Activa / Inactiva | Activa |

**Semilla inicial** (se carga en la migración y se puede editar):

| Clave | Nombre | Abrev. | SAT | Decimales | Mínimo | Incremento |
|---|---|---|---|---|---|---|
| `PZA` | Pieza | pza | H87 | No (0) | 1 | 1 |
| `MT` | Metro | m | MTR | Sí (2) | 0.5 | 0.5 |
| `KG` | Kilogramo | kg | KGM | Sí (3) | 0.25 | 0.25 |
| `LT` | Litro | L | LTR | Sí (2) | 0.5 | 0.5 |
| `CJA` | Caja | caja | XBX | No (0) | 1 | 1 |
| `PAQ` | Paquete | paq | XPK | No (0) | 1 | 1 |
| `PAR` | Par | par | PR | No (0) | 1 | 1 |
| `ROL` | Rollo | rollo | XRO | No (0) | 1 | 1 |
| `SRV` | Servicio | serv | E48 | No (0) | 1 | 1 |

> ⚠️ **Verificar** las claves SAT de la semilla contra el catálogo `c_ClaveUnidad` vigente antes de cargarla.

**Cómo se ve en la tienda:**

```text
Cable THW cal. 12            $18.50 / m
Cantidad: [ − ] 2.5 m [ + ]        ← sube de 0.5 en 0.5
Subtotal: $46.25

Martillo de uña 16 oz       $189.00 / pza
Cantidad: [ − ] 1 pza [ + ]        ← solo enteros
```

**Qué cambia en el resto del sistema** al aceptar decimales:

| Dónde | Cambio |
|---|---|
| Carrito y `ORDER_ITEM.quantity` | De entero a `numeric(12,3)`, validado contra los decimales, el mínimo y el incremento de la unidad |
| `EXISTENCIA.stock` y `reserved` ([04](04-catalogos-empresa-sucursales.md)) | Ya son `numeric`; se redondean a los decimales de la unidad |
| `ORDER_ITEM` | Guarda **copia** de la unidad (nombre, abreviatura y clave SAT) para que un cambio en el catálogo no altere pedidos ni facturas |
| Factura | `ClaveUnidad` = la clave SAT de la unidad; `Unidad` = su nombre |

---

## 6. Códigos: SKU automático y código de barras

| | SKU | Código de barras |
|---|---|---|
| Quién lo pone | El sistema | El admin (o el lector) |
| Formato | `P-` + 6 dígitos | EAN-8, EAN-13 o UPC-A |
| Obligatorio | Sí | No |
| Editable | No | Sí |
| Único | Sí | Sí, si tiene |
| Para qué | Identificar el producto en pedidos, importaciones y reportes | Buscar el producto con lector en mostrador y en el admin |

- El SKU sale de una **secuencia de PostgreSQL**, así que no se repite aunque dos administradores den de alta productos al mismo tiempo.
- El buscador del admin y el de mostrador aceptan **nombre, SKU o código de barras**. Un lector de código de barras USB funciona como teclado y no necesita programación adicional.
- El buscador de la tienda en línea ya busca por SKU (D-19); el código de barras **no** se muestra al cliente.

```sql
CREATE SEQUENCE contenido.seq_producto_sku;

ALTER TABLE contenido.producto
    ALTER COLUMN sku SET DEFAULT 'P-' || lpad(nextval('contenido.seq_producto_sku')::text, 6, '0'),
    ADD CONSTRAINT ck_producto_barcode CHECK (codigo_barras IS NULL OR codigo_barras ~ '^[0-9]{8,14}$');

CREATE UNIQUE INDEX ux_producto_barcode ON contenido.producto (codigo_barras)
    WHERE codigo_barras IS NOT NULL;
```

El dígito verificador del código de barras se valida en la API (FluentValidation), no en la base de datos.

---

## 7. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-PR01 | **Alta rápida** con imagen principal y nombre; el producto queda en **Borrador** con SKU asignado |
| RF-PR02 | **Editar** todos los campos de la sección 3 |
| RF-PR03 | **Publicar** un borrador solo si está completo; si no, mostrar lo que le falta |
| RF-PR04 | **Desactivar** y **reactivar** productos |
| RF-PR05 | Al elegir la **categoría**, copiar sus datos SAT sugeridos a los campos vacíos |
| RF-PR06 | **Lista de productos** con búsqueda por nombre, SKU o código de barras, y filtros por categoría, estado y "le falta…" |
| RF-PR07 | **Imágenes:** subir hasta 5, ordenar, elegir la principal, texto alternativo y eliminar (la principal no se puede quedar vacía) |
| RF-PR08 | **Búsqueda con lector** de código de barras en el admin |
| RF-PR09 | **Importar** productos desde Excel/CSV (`products/import`, ya previsto en 03): crea borradores y publica los completos. Las imágenes se suben después o con un ZIP cuyos archivos se llamen como el SKU o el código de barras |
| RF-PR10 | **Exportar** el catálogo a Excel/CSV |
| RF-PR11 | Las listas SAT (clave producto/servicio y unidad) son **buscables** por clave o descripción, porque `c_ClaveProdServ` tiene más de 50 mil claves |
| RF-CA01 | **Categorías:** alta, edición, orden, activar o desactivar, con sus datos SAT sugeridos |
| RF-CA02 | Al cambiar los datos SAT de una categoría, ofrecer aplicarlos a los productos que tenían el valor anterior |
| RF-UM01 | **Unidades de medida:** listar, crear, editar, activar y desactivar con los campos de la sección 5.1 |
| RF-UM02 | Cargar la **semilla** de unidades comunes en la primera migración |
| RF-UM03 | El carrito, el mostrador y los pedidos respetan los **decimales, mínimo e incremento** de la unidad del producto |
| RF-UM04 | La tienda muestra el precio **por unidad** ("$18.50 / m") y la cantidad con su abreviatura |

---

## 8. Reglas de negocio

| ID | Regla |
|---|---|
| RN-PR01 | Para el **alta** solo se exigen imagen principal y nombre |
| RN-PR02 | Para **publicar** se exigen además: categoría activa, precio > 0, clave producto/servicio, unidad, objeto de impuesto y tasa de IVA |
| RN-PR03 | Solo los productos **Publicados** aparecen en la tienda, se pueden agregar al carrito y se pueden vender |
| RN-PR04 | Un producto publicado no puede quedarse sin un dato obligatorio: la API rechaza el cambio (`409`) en vez de regresarlo a borrador |
| RN-PR05 | El SKU es automático, único e inmutable |
| RN-PR06 | El código de barras es opcional; si se captura, es único y con dígito verificador válido |
| RN-PR07 | El precio se captura **con IVA**. El precio sin IVA y el IVA se calculan para la factura |
| RN-PR08 | Cambiar el precio **no** afecta pedidos existentes: cada renglón guarda su precio (ya en 03) |
| RN-PR09 | Los productos no se eliminan; se desactivan. Un borrador sin pedidos sí se puede **descartar** (eliminar) |
| RN-PR10 | No se puede desactivar una categoría con productos publicados |
| RN-PR11 | Los datos SAT de la categoría solo se **sugieren**; el valor que manda es el del producto |
| RN-PR12 | Nombre único entre productos no inactivos, comparando sin mayúsculas ni acentos |
| RN-UM01 | Toda unidad tiene **clave SAT**. Clave y nombre únicos |
| RN-UM02 | Si la unidad **no acepta decimales**, sus decimales son 0 y su mínimo e incremento son enteros |
| RN-UM03 | Una cantidad es válida si es ≥ mínimo, tiene como máximo los decimales de la unidad y es múltiplo del incremento. Se valida en el navegador **y** en `fn_crear_pedido` |
| RN-UM04 | No se puede desactivar una unidad usada por productos publicados |
| RN-UM05 | No se puede cambiar "acepta decimales" de **sí** a **no** si algún producto con esa unidad tiene existencias con decimales |
| RN-UM06 | Los pedidos guardan copia de la unidad; cambiar el catálogo no altera pedidos ni facturas anteriores |

---

## 9. Modelo de datos

Reemplaza a `PRODUCT` y `CATEGORY` de [03](03-tienda-en-linea.md#12-modelo-de-datos). Los campos `stock` y `reserved` se movieron a `EXISTENCIA` por almacén (D-25).

```mermaid
erDiagram
    CATEGORY ||--o{ PRODUCT : agrupa
    PRODUCT ||--|{ PRODUCT_IMAGE : "tiene (mín. 1)"
    PRODUCT ||--o{ EXISTENCIA : "existe en"
    SAT_CLAVE_PROD_SERV ||--o{ PRODUCT : clasifica
    UNIDAD_MEDIDA ||--o{ PRODUCT : "se vende en"
    SAT_CLAVE_UNIDAD ||--o{ UNIDAD_MEDIDA : "se factura como"
    SAT_CLAVE_PROD_SERV |o--o{ CATEGORY : sugiere
    UNIDAD_MEDIDA |o--o{ CATEGORY : sugiere

    PRODUCT {
        uuid id PK
        varchar sku UK "P-000123, automático"
        varchar codigo_barras UK "opcional"
        varchar name
        varchar slug UK
        varchar estado "borrador | publicado | inactivo"
        uuid category_id FK "null en borrador"
        varchar short_description
        text description
        numeric price "12,2 con IVA; null en borrador"
        varchar clave_prod_serv FK
        uuid unidad_medida_id FK
        char objeto_impuesto "01 | 02 | 03"
        numeric tasa_iva "0.16 | 0.08 | 0 | null = exento"
        tsvector search_vector "nombre, descripción, SKU"
        timestamptz published_at
        timestamptz updated_at
        uuid updated_by FK
    }
    CATEGORY {
        uuid id PK
        varchar name
        varchar slug UK
        varchar image_key
        int sort_order
        varchar clave_prod_serv_sugerida FK
        uuid unidad_medida_sugerida_id FK
        char objeto_impuesto_sugerido
        numeric tasa_iva_sugerida
        boolean is_active
    }
    PRODUCT_IMAGE {
        uuid id PK
        uuid product_id FK
        varchar image_key
        varchar alt_text
        int sort_order "0 = principal"
    }
    SAT_CLAVE_PROD_SERV {
        varchar clave PK "8 dígitos"
        varchar descripcion
        tsvector busqueda
    }
    UNIDAD_MEDIDA {
        uuid id PK
        varchar clave UK "PZA, MT, KG"
        varchar nombre UK
        varchar abreviatura
        varchar nombre_plural
        varchar clave_unidad_sat FK "H87, MTR, KGM"
        boolean acepta_decimales
        smallint decimales "0 a 3"
        numeric cantidad_minima
        numeric incremento
        boolean is_active
    }
    SAT_CLAVE_UNIDAD {
        varchar clave PK "H87"
        varchar nombre
    }
```

Una restricción en la base de datos asegura que un producto publicado esté completo, aunque alguien lo edite directamente en Supabase:

```sql
ALTER TABLE contenido.producto ADD CONSTRAINT ck_producto_publicable CHECK (
    estado <> 'publicado' OR (
        category_id IS NOT NULL AND price > 0
        AND clave_prod_serv IS NOT NULL AND unidad_medida_id IS NOT NULL
        AND objeto_impuesto IS NOT NULL));

ALTER TABLE contenido.unidad_medida
    ADD CONSTRAINT ck_um_decimales CHECK (decimales BETWEEN 0 AND 3),
    ADD CONSTRAINT ck_um_enteros CHECK (acepta_decimales OR decimales = 0),
    ADD CONSTRAINT ck_um_cantidades CHECK (cantidad_minima > 0 AND incremento > 0);
```

La vista pública `v_public_products` (D-05, D-13) filtra `estado = 'publicado'` y **no** expone código de barras, claves SAT ni datos de auditoría.

---

## 10. Endpoints del admin

| Método | Ruta | Uso |
|---|---|---|
| GET | `/api/admin/products?q=&categoria=&estado=&falta=` | Lista; `q` busca por nombre, SKU o código de barras |
| GET | `/api/admin/products/by-barcode/{codigo}` | Búsqueda con lector |
| POST | `/api/admin/products` | Alta rápida (multipart: imagen + nombre) |
| GET · PUT | `/api/admin/products/{id}` | Detalle y edición |
| POST | `/api/admin/products/{id}/publish` | Publicar (valida RN-PR02; `422` con la lista de faltantes) |
| PATCH | `/api/admin/products/{id}/estado` | Desactivar o reactivar |
| DELETE | `/api/admin/products/{id}` | Descartar borrador sin pedidos |
| POST · PUT · DELETE | `/api/admin/products/{id}/images[/{imageId}]` | Imágenes |
| POST | `/api/admin/products/import` · GET `/export` | Excel/CSV |
| GET · POST · PUT | `/api/admin/categories` | Categorías |
| POST | `/api/admin/categories/{id}/apply-sat` | Aplicar datos SAT a productos con el valor anterior |
| GET | `/api/admin/catalogos/sat/prod-serv?q=` · `/unidades?q=` | Búsqueda en catálogos SAT |
| GET · POST · PUT | `/api/admin/unidades-medida` | Catálogo de unidades de medida |
| PATCH | `/api/admin/unidades-medida/{id}/estatus` | Activar o desactivar (valida RN-UM04) |

---

## 11. Pantallas del admin

```text
┌ Productos ──────────────────────────────────────────── [+ Alta rápida] ┐
│ Buscar o escanear: [__________]  Categoría [Todas ▾]  Estado [Todos ▾] │
├──────┬──────────┬──────────────────────┬──────────┬──────────┬─────────┤
│ Foto │ SKU      │ Nombre               │ Precio   │ Estado   │ Falta   │
│ 🖼   │ P-000123 │ Martillo de uña 16oz │ $189.00  │ ✅ Publ. │         │
│ 🖼   │ P-000124 │ Pinzas de presión    │ —        │ 📝 Borr. │ precio, SAT │
└──────┴──────────┴──────────────────────┴──────────┴──────────┴─────────┘

┌ Producto P-000124 · 📝 Borrador ─────────────── [Publicar] ┐
│ [General] [Imágenes] [Datos SAT] [Inventario] [Historial]   │
│                                                             │
│ General                                                     │
│  Nombre*       [Pinzas de presión 10"_____]                 │
│  Categoría     [Herramienta manual ▾]  → sugiere datos SAT  │
│  Precio c/IVA  [$_______]                                   │
│  Cód. barras   [_____________] 📷                           │
│                                                             │
│ Datos SAT (sugeridos por "Herramienta manual")              │
│  Clave prod/serv [27111600 — Herramientas de mano ▾] 🔍     │
│  Unidad de medida [Pieza (pza) · SAT H87 ▾]                 │
│  Objeto imp.     [02 — Sí objeto ▾]   IVA [16 % ▾]          │
└─────────────────────────────────────────────────────────────┘
```

La pestaña **Inventario** muestra las existencias por sucursal y almacén (filtradas por la sucursal del usuario, salvo el Administrador, D-28).

---

## 12. Preguntas abiertas

Las decisiones siguientes quedaron cerradas por la revisión consolidada (`07-requerimientos-cerrados.md`).

| ID | Decisión corregida | Recomendación |
|---|---|---|
| PP-08 | Conversiones | Fuera del núcleo. Caja, rollo o pieza se modelan como unidades de venta separadas hasta confirmar una necesidad real. |
| PP-02 | Variantes | Medidas y presentaciones se crean como productos separados (D-47). |
| PP-03 | Costo | Agregarlo como dato interno opcional solo si se implementa una política de auditoría y margen; no se considera obligatorio para publicar. |
| PP-04 | Marca/modelo | Campos opcionales si el negocio aporta datos reales durante la importación. |
| PP-05 | Venta en línea | Agregar bandera opcional “Vender en línea: sí/no” por producto. |
| PP-06 | Existencia mínima | Implementar mínimo por almacén y alerta en el admin. |
| PP-07 | Volumen/importación | Usar plantilla CSV/Excel; capturar el inventario actual por sucursal y almacén antes del arranque (D-46). |
```
