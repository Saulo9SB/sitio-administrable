# 05 — Catálogo de clientes y tipos de venta

> **Estado:** borrador en definición · **Fecha:** 2026-11-23
> **Para qué:** tener los datos fiscales del cliente listos para **facturar** (CFDI 4.0), ligados a su **nombre y teléfono**, que son los mismos datos que pide la tienda en línea al comprar (RF-T14).
> **Dónde vive:** en el **admin**. El sitio público nunca muestra datos de un cliente (ver sección 6).

## Índice

1. [Resumen](#1-resumen)
2. [Campos del cliente](#2-campos-del-cliente)
3. [Cliente genérico (público en general)](#3-cliente-genérico-público-en-general)
4. [Contactos del cliente](#4-contactos-del-cliente)
5. [Catálogo Tipo de venta](#5-catálogo-tipo-de-venta)
6. [Cómo se liga el cliente con los pedidos](#6-cómo-se-liga-el-cliente-con-los-pedidos)
7. [Requerimientos funcionales](#7-requerimientos-funcionales)
8. [Reglas de negocio](#8-reglas-de-negocio)
9. [Modelo de datos](#9-modelo-de-datos)
10. [Endpoints del admin](#10-endpoints-del-admin)
11. [Pantalla del admin](#11-pantalla-del-admin)
12. [Preguntas abiertas](#12-preguntas-abiertas)

---

## 1. Resumen

```mermaid
flowchart LR
    T["📱 Teléfono + nombre<br/>(lo que da el cliente al comprar)"] --> C["👤 Cliente<br/>datos fiscales + domicilio"]
    C --> K["📇 Contactos<br/>teléfonos y correos"]
    C --> V["💳 Tipo de venta<br/>Contado (hoy) · Crédito (después)"]
    C --> P["🧾 Pedidos y facturas"]
```

- El cliente se **identifica por su teléfono** (10 dígitos) y su nombre.
- **Solo se crea un cliente cuando pide factura** (casilla **"Necesito factura"** en el checkout, D-34). Quien compra sin factura no queda en el catálogo: su pedido conserva nombre y teléfono y entra en la factura global como público en general.
- Guarda los datos que pide el SAT para facturarle: RFC, tipo de persona, razón social, régimen capital, régimen fiscal, uso CFDI y domicilio fiscal.
- Un cliente **genérico** es el que no pide factura: se le factura como **Público en general**, sin capturar sus datos fiscales.
- El **tipo de venta** es un catálogo. Hoy todos los clientes son **Contado**; después se podrá dar de alta **Crédito** sin cambiar el código.
- Los clientes son de la **empresa**, no de una sucursal: un cliente puede comprar en cualquier sucursal (ver PC-05).

---

## 2. Campos del cliente

### Identificación

| Campo | Tipo | Obligatorio | Validación | Ejemplo |
|---|---|---|---|---|
| **Teléfono** | texto (10) | Sí | Solo dígitos, 10 exactos (se quitan espacios, guiones y `+52`). Único (ver PC-01) | `4771234567` |
| **Nombre** | texto (máx. 150) | Sí | Como se llama al cliente en el mostrador | Juan Pérez |
| **Es cliente genérico** | sí/no | Sí | Ver sección 3. Por omisión **no**; solo el admin puede marcarlo | No |
| **Tipo de venta** | lista | Sí | Solo tipos activos. Por omisión **Contado** | Contado |
| **Estatus** | lista | Sí | Activo / Inactivo | Activo |

### Datos fiscales (obligatorios si **no** es genérico)

| Campo | Tipo | Validación | Ejemplo |
|---|---|---|---|
| **Tipo de persona** | lista | Física / Moral | Moral |
| **RFC** | texto (12 o 13) | Moral = 12, física = 13; formato `^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$`; mayúsculas | `CMA1902148X3` |
| **Razón social** | texto (máx. 254) | Tal como en la **Constancia de Situación Fiscal**, **sin** régimen capital | `CONSTRUCTORA MARTINEZ` |
| **Régimen capital** | lista | Solo moral (mismo catálogo que la empresa, [04](04-catalogos-empresa-sucursales.md#régimen-capital-administrable-no-es-catálogo-del-sat)) | S.A. de C.V. |
| **Régimen fiscal** ⭐ | lista (SAT) | Filtrado por tipo de persona | 601 — General de Ley Personas Morales |
| **Uso CFDI** | lista (SAT) | Filtrado por tipo de persona **y** compatible con el régimen fiscal | G03 — Gastos en general |

> ⭐ **Campo agregado:** no estaba en tu lista, pero **CFDI 4.0 exige el régimen fiscal del receptor** y el SAT rechaza la factura sin él. También valida que el uso CFDI sea compatible con ese régimen (por ejemplo, un asalariado en 605 no puede usar G01).

### Domicilio fiscal

| Campo | Tipo | Obligatorio si no es genérico | Validación | Ejemplo |
|---|---|---|---|---|
| **Calle** | texto (máx. 100) | Sí | — | Av. Hidalgo |
| **No. exterior** | texto (máx. 20) | Sí | Texto, porque existe "S/N", "Km 3.5", "Mz 4 Lt 7" | 1520 |
| **No. interior** | texto (máx. 20) | No | — | B |
| **C.P.** | texto (5) | Sí | 5 dígitos y **debe existir** en el catálogo de códigos postales. **Es el único dato del domicilio que valida el SAT**: debe coincidir con la constancia | 37000 |
| **Colonia** | lista por C.P. | Sí | Se elige de las colonias de ese C.P.; opción **"Otra"** para escribirla a mano (D-36) | Centro |
| **Ciudad / municipio** | automático | Sí | Se llena con el C.P.; editable | León |
| **Estado** | automático | Sí | Se llena con el C.P. (SAT `c_Estado`) | Guanajuato |
| **País** | lista | Sí | Por omisión México (`MEX`) | México |

**Catálogo de códigos postales y colonias (D-36):** se carga una vez desde **SEPOMEX** (Correos de México, descarga gratuita) o desde `c_CodigoPostal` / `c_Colonia` del SAT. Son ~150 mil renglones, que caben en el plan gratis de Supabase. El admin tiene un botón **Importar catálogo de C.P.** para actualizarlo unas veces al año. Se usa también en la **dirección de entrega a domicilio** del checkout. *Verificar la fuente y su formato vigente antes de programar.*

```text
C.P.* [37000] ✓  → Estado: Guanajuato · Municipio: León
Colonia* [Centro ▾]   (León de los Aldama Centro · Centro · ... · Otra…)
```

> 💡 Para el SAT solo importan **RFC, razón social, C.P., régimen fiscal y uso CFDI**; deben coincidir **exactamente** con la constancia del cliente. El resto del domicilio sirve para entregas y para imprimir la factura. Recomendación: pedirle al cliente su **Constancia de Situación Fiscal** y capturar desde ahí (ver PC-04).

---

## 3. Cliente genérico (público en general)

| | Cliente genérico (**sí**) | Cliente con factura (**no**) |
|---|---|---|
| Para quién | Quien compra y no pide factura | Quien pide factura a su nombre |
| Datos obligatorios | Teléfono y nombre | Teléfono, nombre, datos fiscales y domicilio fiscal |
| RFC | `XAXX010101000` (fijo, no editable) | El del cliente |
| Razón social | `PUBLICO EN GENERAL` (fijo) | La del cliente |
| Régimen fiscal | 616 — Sin obligaciones fiscales (fijo) | El del cliente |
| Uso CFDI | S01 — Sin efectos fiscales (fijo) | El del cliente |
| C.P. | El de la sucursal o empresa que vende | El del cliente |
| Cómo se factura | Entra en la **factura global** del periodo | Factura individual |

- Como los clientes se crean al pedir factura (D-34), **la web nunca crea clientes genéricos**. El admin puede crearlos a mano (por ejemplo, un cliente frecuente de mostrador que no factura pero del que se quiere el historial).
- Los pedidos **sin cliente** se facturan igual que un genérico: en la factura global.
- Al marcar **genérico**, los campos fiscales se llenan solos y se bloquean.
- Al desmarcarlo, se vacían y se vuelven obligatorios.
- Un cliente genérico puede pasar a "con factura" en cualquier momento (por ejemplo, cuando pide su primera factura). Sus pedidos anteriores no cambian.

> ⚠️ **Verificar** los valores fijos del público en general (RFC, régimen 616, uso S01 y reglas de la factura global) contra la guía de llenado vigente del SAT antes de implementar.

---

## 4. Contactos del cliente

Un cliente puede tener **varios contactos** (el comprador, el contador, el residente de obra), cada uno con teléfono y correo.

| Campo | Tipo | Obligatorio | Validación |
|---|---|---|---|
| **Nombre del contacto** | texto (máx. 150) | Sí | — |
| **Teléfono** | texto (10) | Uno de los dos | 10 dígitos |
| **Correo** | texto (máx. 254) | Uno de los dos | Formato de correo |
| **Recibe facturas** | sí/no | Sí | Si es sí, el correo es obligatorio |
| **Principal** | sí/no | Sí | Solo uno por cliente |
| **Estado** | lista | Sí | **Confirmado** / **Pendiente** (lo agregó la web y el admin debe confirmar que pertenece al cliente) |

**Un cliente por RFC (D-35):** una constructora es **un solo cliente**; cada comprador o residente de obra es un **contacto** con su propio teléfono. El teléfono principal del cliente es el de su contacto principal, y **un teléfono pertenece a un solo cliente** (sea principal o contacto).

- Los "**correos de contacto**" a los que se envía la factura son los de los contactos con **Recibe facturas = sí**.
- Al crear el cliente, el nombre y teléfono principales generan el **contacto principal** automáticamente.

---

## 5. Catálogo Tipo de venta

| Campo | Tipo | Ejemplo Contado | Ejemplo Crédito (futuro) |
|---|---|---|---|
| **Clave** | texto (máx. 10) | `CONT` | `CRED30` |
| **Nombre** | texto | Contado | Crédito 30 días |
| **Es crédito** | sí/no | No | Sí |
| **Días de crédito** | entero | 0 | 30 |
| **Forma de pago SAT** | lista | Según cómo pague (01 efectivo, 03 transferencia, 04 tarjeta) | 99 — Por definir |
| **Método de pago SAT** | lista | **PUE** (pago en una sola exhibición) | **PPD** (pago en parcialidades o diferido) |
| **Estatus** | lista | Activo | Inactivo hasta habilitarlo |

- **Hoy solo existe Contado**, se carga como semilla y es el valor por omisión.
- El tipo de venta **define el método de pago del CFDI**: contado → PUE, crédito → PPD. Con PPD, cada pago posterior requiere un **complemento de pago** (REP); eso entra cuando se habilite el crédito.
- **Para habilitar crédito después** harán falta en el cliente: límite de crédito, saldo, días de crédito y bloqueo por vencido (no se crean todavía, ver PC-06).

---

## 6. Cómo se liga el cliente con los pedidos

```mermaid
sequenceDiagram
    participant W as Cliente en la web
    participant N as Nuxt (servidor)
    participant DB as PostgreSQL
    participant A as Admin

    W->>N: Pedido con nombre + teléfono (+ datos fiscales si marcó "Necesito factura")
    N->>DB: fn_crear_pedido(...)
    DB->>DB: Normaliza teléfono y lo busca en los contactos de todos los clientes
    alt El teléfono ya es de un cliente
        DB->>DB: Liga el pedido al cliente (no modifica sus datos)
    else Teléfono nuevo, marcó "Necesito factura" y el RFC ya existe
        DB->>DB: Liga el pedido al cliente de ese RFC y agrega el teléfono como contacto PENDIENTE
    else Teléfono nuevo, marcó "Necesito factura" y RFC nuevo
        DB->>DB: Crea cliente con los datos fiscales capturados
    else No existe y NO pidió factura
        DB->>DB: Pedido sin cliente (factura global)
    end
    DB-->>N: Folio y token (nunca datos del cliente)
    A->>DB: Revisa los datos fiscales y genera la factura del pedido
```

### 6.1 La casilla "Necesito factura" en el checkout

```text
Tus datos
  Nombre*   [Juan Pérez__________]   Teléfono* [477 123 4567]
  Correo    [___________________]
  [✓] Necesito factura
  ┌─────────────────────────────────────────────────────────────┐
  │ RFC*            [CMA1902148X3]   → Persona moral (automático) │
  │ Razón social*   [CONSTRUCTORA MARTINEZ_______________]       │
  │                 Como aparece en tu Constancia, sin S.A. de C.V.│
  │ Régimen fiscal* [601 General de Ley Personas Morales ▾]      │
  │ Uso CFDI*       [G03 Gastos en general ▾]                     │
  │ C.P. fiscal*    [37000]                                        │
  │ Correo para la factura* [conta@constructora.mx]               │
  └─────────────────────────────────────────────────────────────┘
```

| Campo | Regla |
|---|---|
| **RFC** | Obligatorio. El **tipo de persona se deduce** de su longitud (12 = moral, 13 = física); no se pregunta |
| **Razón social, régimen fiscal, uso CFDI, C.P.** | Obligatorios: son los que valida el SAT. Las listas se filtran por tipo de persona |
| **Correo para la factura** | Obligatorio; crea el contacto principal con **recibe facturas = sí** |
| **Régimen capital y domicilio completo** | No se piden en la web para no alargar la compra. El admin los completa si hacen falta |
| Casilla sin marcar | No aparece nada extra y la compra sigue igual de rápida |

**Si el teléfono ya es de un cliente**, los datos fiscales que se escriban en la web **no sobrescriben** los guardados (así nadie puede cambiar los datos de otro con solo saber su teléfono). Se guardan como **copia en el pedido** y, si son distintos, el admin ve el aviso "Datos de factura distintos a los del cliente" y decide cuáles usar.

**Antes de facturar**, el admin revisa los datos capturados en la web (estado *Datos fiscales por revisar*), porque un error en RFC, razón social o C.P. hace que el SAT rechace la factura.

### 6.2 Otras reglas

- La búsqueda por teléfono ocurre **dentro de la base de datos**. El sitio público **nunca** devuelve el nombre, RFC ni domicilio de un cliente, aunque alguien escriba un teléfono ajeno: así no se pueden "consultar" clientes desde la web.
- El pedido guarda **copia** del nombre y teléfono capturados (como hoy en `CUSTOMER_ORDER`) **y** el `cliente_id`. Si el cliente cambia su nombre después, el pedido conserva el original.
- Si en el mostrador el cliente da su teléfono, el vendedor lo encuentra al instante y ve si tiene datos para factura.
- El nombre del cliente existente **no se sobrescribe** con lo que se escriba en la web; si es distinto, el pedido conserva el nombre capturado y el admin lo ve marcado.

---

## 7. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-CL01 | El admin puede **listar** clientes con búsqueda por teléfono, nombre, razón social o RFC, y filtros por genérico, tipo de venta y estatus |
| RF-CL02 | El admin puede **crear** y **editar** clientes con los campos de la sección 2 |
| RF-CL03 | Al marcar o desmarcar **genérico**, los datos fiscales se llenan y bloquean, o se vacían y se vuelven obligatorios |
| RF-CL04 | Las listas de **régimen fiscal** y **uso CFDI** se filtran por tipo de persona; el uso CFDI además por régimen fiscal |
| RF-CL05 | RFC, C.P. y teléfono se validan en vivo y se normalizan (mayúsculas, solo dígitos) |
| RF-CL06 | El admin puede agregar, editar y desactivar **contactos** del cliente y marcar cuáles **reciben facturas** |
| RF-CL07 | El detalle del cliente muestra su **historial de pedidos** (con el filtro de sucursal del usuario, D-26) |
| RF-CL08 | El admin puede **activar o desactivar** clientes |
| RF-CL09 | Un pedido de la web se liga a un cliente existente por teléfono. Si no existe, **solo se crea el cliente si marcó "Necesito factura"**; si no, el pedido queda sin cliente (sección 6) |
| RF-CL11 | El checkout tiene la casilla **"Necesito factura"** que muestra RFC, razón social, régimen fiscal, uso CFDI, C.P. y correo para la factura (sección 6.1) |
| RF-CL12 | Los clientes creados desde la web quedan en estado **Datos fiscales por revisar** hasta que el admin los confirma |
| RF-CL13 | El pedido muestra si **pidió factura** y avisa si los datos capturados difieren de los del cliente |
| RF-CL10 | El admin puede **cambiar el cliente** de un pedido (por ejemplo, si el cliente usó otro teléfono) |
| RF-TV01 | El admin puede **administrar** el catálogo de tipos de venta |
| RF-TV02 | Hoy solo **Contado** está activo y es el valor por omisión |

---

## 8. Reglas de negocio

| ID | Regla |
|---|---|
| RN-CL01 | El teléfono se guarda **normalizado** a 10 dígitos y **pertenece a un solo cliente**, como teléfono principal o de contacto (D-35) |
| RN-CL02 | Cliente **genérico** = RFC `XAXX010101000`, razón social `PUBLICO EN GENERAL`, régimen 616 y uso S01, fijos y no editables |
| RN-CL03 | Cliente **no genérico** = RFC, tipo de persona, razón social, régimen fiscal, uso CFDI, C.P. y domicilio obligatorios |
| RN-CL04 | RFC de 12 caracteres para persona moral y 13 para física. Régimen capital solo para moral |
| RN-CL05 | El RFC `XAXX010101000` solo se permite en clientes genéricos. Un **RFC real es único**: una empresa con varios compradores es un cliente con varios contactos (D-35) |
| RN-CL16 | Si en la web llega un teléfono nuevo con un RFC existente, el pedido se liga a ese cliente y el teléfono se agrega como **contacto pendiente**. El admin lo confirma o lo rechaza; mientras esté pendiente no se factura a ese RFC sin revisión |
| RN-CL17 | El C.P. debe existir en el catálogo; la colonia se elige de las de ese C.P. o se escribe con "Otra" (D-36) |
| RN-CL06 | Régimen fiscal y uso CFDI deben ser compatibles con el tipo de persona y entre sí, según los catálogos del SAT |
| RN-CL07 | Solo un contacto **principal** por cliente. Un contacto que **recibe facturas** debe tener correo |
| RN-CL08 | Todo cliente tiene **tipo de venta**; por omisión **Contado**. No se puede asignar un tipo inactivo |
| RN-CL09 | Los clientes **no se eliminan**, se desactivan. Un cliente inactivo que vuelve a comprar por la web se **reactiva** automáticamente |
| RN-CL10 | El sitio público nunca devuelve datos de un cliente |
| RN-CL11 | Al facturar se usan los datos fiscales **vigentes** en ese momento y se guarda una **copia** en la factura |
| RN-CL12 | La web **solo crea un cliente** si el comprador marcó "Necesito factura" y su teléfono no existe. Sin la casilla no se crea nada |
| RN-CL13 | La web **nunca modifica** un cliente existente: los datos fiscales capturados quedan como copia en el pedido |
| RN-CL14 | En la web el tipo de persona se deduce del RFC (12 = moral, 13 = física) |
| RN-CL15 | Pedido sin cliente = se factura en la **factura global** del periodo como público en general |

---

## 9. Modelo de datos

```mermaid
erDiagram
    TIPO_VENTA ||--o{ CLIENTE : "asignado a"
    CLIENTE ||--o{ CLIENTE_CONTACTO : tiene
    CLIENTE ||--o{ CUSTOMER_ORDER : "compra"
    SAT_REGIMEN_FISCAL |o--o{ CLIENTE : clasifica
    SAT_USO_CFDI |o--o{ CLIENTE : "uso"
    REGIMEN_CAPITAL |o--o{ CLIENTE : "solo moral"
    SAT_ESTADO |o--o{ CLIENTE : "estado"
    SAT_PAIS ||--o{ CLIENTE : "país"

    CLIENTE {
        bigint id PK
        varchar telefono UK "10 dígitos normalizado"
        varchar nombre
        boolean es_generico
        bigint tipo_venta_id FK
        char tipo_persona "F | M, null si genérico"
        varchar rfc
        varchar razon_social
        bigint regimen_capital_id FK
        varchar regimen_fiscal FK
        varchar uso_cfdi FK
        varchar calle
        varchar no_exterior
        varchar no_interior
        varchar colonia
        varchar ciudad
        varchar estado FK
        char codigo_postal
        char pais FK "MEX"
        smallint estatus
        boolean datos_por_revisar "true si lo creó la web"
        timestamptz created_at
        bigint created_by "null si lo creó la web"
    }
    CLIENTE_CONTACTO {
        bigint id PK
        bigint cliente_id FK
        varchar nombre
        varchar telefono
        varchar correo
        boolean recibe_facturas
        boolean es_principal
        varchar estado "confirmado | pendiente"
        boolean activo
    }
    CODIGO_POSTAL {
        char cp PK
        varchar estado
        varchar municipio
        varchar ciudad
    }
    COLONIA {
        bigint id PK
        char cp FK
        varchar nombre
        varchar tipo "colonia, fraccionamiento..."
    }
    TIPO_VENTA {
        bigint id PK
        varchar clave UK
        varchar nombre
        boolean es_credito
        int dias_credito
        varchar metodo_pago_sat "PUE | PPD"
        smallint estatus
    }
    CUSTOMER_ORDER {
        bigint id PK
        bigint cliente_id FK "nuevo, null si no pidió factura"
        varchar customer_name "copia"
        varchar customer_phone "copia"
        boolean requiere_factura "nuevo: la casilla"
        jsonb datos_factura "nuevo: copia de lo capturado en la web"
    }
```

Restricciones principales (el SQL real sale de las migraciones de EF Core):

```sql
-- Un teléfono pertenece a un solo cliente (se valida en los contactos, que incluyen al principal)
CREATE UNIQUE INDEX ux_contacto_telefono ON contenido.cliente_contacto (telefono)
    WHERE activo AND telefono IS NOT NULL;

-- RFC real único (el genérico se puede repetir)
CREATE UNIQUE INDEX ux_cliente_rfc ON contenido.cliente (rfc)
    WHERE NOT es_generico;

ALTER TABLE contenido.cliente
    ADD CONSTRAINT ck_cliente_telefono CHECK (telefono ~ '^[0-9]{10}$'),
    ADD CONSTRAINT ck_cliente_cp CHECK (codigo_postal IS NULL OR codigo_postal ~ '^[0-9]{5}$'),
    -- Genérico: valores fijos del público en general
    ADD CONSTRAINT ck_cliente_generico CHECK (
        NOT es_generico OR (rfc = 'XAXX010101000' AND razon_social = 'PUBLICO EN GENERAL'
                            AND regimen_fiscal = '616' AND uso_cfdi = 'S01')),
    -- No genérico: datos fiscales completos
    ADD CONSTRAINT ck_cliente_fiscal CHECK (
        es_generico OR (tipo_persona IS NOT NULL AND rfc IS NOT NULL AND razon_social IS NOT NULL
                        AND regimen_fiscal IS NOT NULL AND uso_cfdi IS NOT NULL
                        AND codigo_postal IS NOT NULL AND rfc <> 'XAXX010101000')),
    ADD CONSTRAINT ck_cliente_rfc_longitud CHECK (
        es_generico OR (tipo_persona = 'M' AND length(rfc) = 12)
                    OR (tipo_persona = 'F' AND length(rfc) = 13)),
    ADD CONSTRAINT ck_cliente_capital_solo_moral CHECK (
        tipo_persona = 'M' OR regimen_capital_id IS NULL);

-- Un solo contacto principal por cliente
CREATE UNIQUE INDEX ux_contacto_principal ON contenido.cliente_contacto (cliente_id) WHERE es_principal;
```

**Catálogos del SAT nuevos** (semilla en la migración, verificar contra el Anexo 20 vigente): `c_Estado` (32 estados de México), `c_Pais` (con `MEX` por omisión), y la tabla de **compatibilidad régimen fiscal × uso CFDI** que publica el SAT.

**Datos personales:** la tabla `cliente` guarda datos personales (LFPDPPP). El aviso de privacidad del sitio (RF-F, D-09) debe mencionar que se guardan para facturación y seguimiento de pedidos.

---

## 10. Endpoints del admin

| Método | Ruta | Uso |
|---|---|---|
| GET | `/api/admin/clientes?q=&generico=&tipoVenta=&estatus=` | Lista y búsqueda |
| GET | `/api/admin/clientes/por-telefono/{telefono}` | Búsqueda rápida en mostrador |
| GET | `/api/admin/clientes/{id}` | Detalle con contactos |
| POST | `/api/admin/clientes` | Alta (crea el contacto principal) |
| PUT | `/api/admin/clientes/{id}` | Edición |
| PATCH | `/api/admin/clientes/{id}/estatus` | Activar o desactivar |
| GET | `/api/admin/clientes/{id}/pedidos` | Historial (filtrado por sucursal) |
| POST · PUT · PATCH | `/api/admin/clientes/{id}/contactos[/{contactoId}]` | Contactos |
| PATCH | `/api/admin/orders/{id}/cliente` | Cambiar el cliente de un pedido |
| GET · POST · PUT | `/api/admin/tipos-venta` | Catálogo |
| GET | `/api/admin/catalogos/sat/estados` · `/paises` · `/uso-cfdi?tipoPersona=&regimen=` | Listas |

---

## 11. Pantalla del admin

Menú: **Catálogos → Clientes · Tipos de venta**.

```text
┌ Cliente ──────────────────────────────────────────────────────────────┐
│ Teléfono* [477 123 4567]   Nombre* [Juan Pérez____________]            │
│ Tipo de venta* [Contado ▾]   Estatus [● Activo]                        │
│ [ ] Cliente genérico (público en general)                              │
│                                                                        │
│ ─ Datos fiscales ─────────────────────────────────────────────────────│
│ Tipo de persona* (•) Moral ( ) Física                                  │
│ RFC* [CMA1902148X3]  ✓      Régimen capital [S.A. de C.V. ▾]           │
│ Razón social* [CONSTRUCTORA MARTINEZ_____________________]             │
│ Régimen fiscal* [601 General de Ley Personas Morales ▾]                │
│ Uso CFDI* [G03 Gastos en general ▾]                                    │
│                                                                        │
│ ─ Domicilio fiscal ───────────────────────────────────────────────────│
│ Calle* [Av. Hidalgo_______]  No. ext* [1520]  No. int [B__]            │
│ Colonia* [Centro_______]  Ciudad* [León_______]                        │
│ Estado* [Guanajuato ▾]  C.P.* [37000]  País* [México ▾]                │
│                                                                        │
│ ─ Contactos ────────────────────────────────────── [+ Agregar] ──────│
│ ★ Juan Pérez     477 123 4567   juan@constructora.mx   🧾 Facturas     │
│   Ana López      477 765 4321   conta@constructora.mx  🧾 Facturas     │
│                                                                        │
│                                         [Cancelar]  [Guardar cliente]  │
└────────────────────────────────────────────────────────────────────────┘
```

---

## 12. Preguntas abiertas

Las decisiones siguientes quedaron cerradas por la revisión consolidada (`07-requerimientos-cerrados.md`).

| ID | Decisión corregida | Recomendación |
|---|---|---|
| PC-04 | Constancia fiscal | Permitir carga de Constancia únicamente como evidencia opcional; no copiar datos automáticamente sin revisión administrativa. |
| PC-05 | Alcance del cliente | Los clientes pertenecen a la empresa; el historial se filtra por sucursal según permisos (D-44). |
| PC-06 | Crédito | Fuera de esta versión. Cuando se habilite, diseñar límite, saldo, bloqueos y estado de cuenta. |
| PC-08 | PAC y timbrado | Fuera de esta versión. Antes de implementar se requiere elegir PAC y confirmar CSD, serie y folios (D-45). |

**Recomendación añadida:** la retención inicial será de 2 años para datos personales sin obligación fiscal pendiente, pero requiere revisión legal antes de producción.
