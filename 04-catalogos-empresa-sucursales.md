# 04 — Catálogos: empresa, sucursales y almacenes

> **Estado:** borrador en definición · **Fecha:** 2026-11-23
> **Dónde vive:** solo en el **admin** (Vue + TS → ASP.NET Core → PostgreSQL). El sitio público no los muestra, salvo los datos de sucursal que se decidan para "recoger en mostrador".

## Índice

1. [Resumen](#1-resumen)
2. [Catálogo Empresa](#2-catálogo-empresa)
3. [Catálogo Sucursales](#3-catálogo-sucursales)
4. [Almacenes y el almacén principal A01](#4-almacenes-y-el-almacén-principal-a01)
5. [Catálogos del SAT de apoyo](#5-catálogos-del-sat-de-apoyo)
6. [Requerimientos funcionales](#6-requerimientos-funcionales)
7. [Reglas de negocio](#7-reglas-de-negocio)
8. [Modelo de datos](#8-modelo-de-datos)
9. [Endpoints del admin](#9-endpoints-del-admin)
10. [Pantallas del admin](#10-pantallas-del-admin)
11. [Impacto en la tienda en línea](#11-impacto-en-la-tienda-en-línea)
12. [Preguntas abiertas](#12-preguntas-abiertas)

---

## 1. Resumen

Tres catálogos jerárquicos:

```mermaid
flowchart LR
    E["🏢 Empresa<br/>RFC, razón social, régimen"] -->|1 a N| S["🏬 Sucursal<br/>abreviatura, nombre, encargado"]
    S -->|1 a N| A["📦 Almacén<br/>A01 = principal (siempre existe)"]
```

- Hay **una sola empresa** (D-23). Tiene una o varias **sucursales**, cada una en su propia ubicación.
- Cada **sucursal** tiene **siempre** un almacén principal con código **A01**, que se crea solo al dar de alta la sucursal y no se puede borrar. Puede tener almacenes adicionales (`A02`, `A03`…). Todas las sucursales tienen su propio `A01`: el código se repite, pero cada uno pertenece a una sola sucursal.
- **Cada sucursal vende solo lo que hay en sus almacenes**, y cada usuario ve y vende solo lo de su sucursal, salvo el **Administrador**, que ve todo (D-25, D-26, D-28).
- Nada se elimina físicamente: se **desactiva** (estatus *Inactivo*), igual que los administradores (D-11).

---

## 2. Catálogo Empresa

Como hay una sola empresa (D-23), la pantalla es **un formulario** ("Datos de la empresa"), no una lista. La tabla conserva su `id` para poder abrir a varias empresas después sin migrar.

| Campo | Tipo | Obligatorio | Validación | Ejemplo |
|---|---|---|---|---|
| **Abreviatura** | texto (máx. 10) | Sí | Mayúsculas, letras y números, única | `FERRLEON` |
| **Razón social** | texto (máx. 254) | Sí | Tal como aparece en la **Constancia de Situación Fiscal**, **sin** el régimen capital | `FERRETERIA EL TORNILLO` |
| **Tipo de persona** | lista | Sí | Física / Moral | Moral |
| **RFC** | texto (12 o 13) | Sí | Moral = 12 caracteres, física = 13. Formato `^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{3}$`. Único | `FTO150312AB1` |
| **Régimen fiscal** | lista (SAT) | Sí | Solo los regímenes que aplican al tipo de persona elegido | 601 — General de Ley Personas Morales |
| **Régimen capital** | lista | Solo moral | Se oculta y queda vacío si es persona física | S.A. de C.V. |
| **Uso CFDI** | lista (SAT) | Sí | Solo los usos que aplican al tipo de persona (ver nota) | G03 — Gastos en general |
| **Estatus** | lista | Sí | Activo / Inactivo | Activo |

> 💡 **Por qué la razón social va sin régimen capital:** desde CFDI 4.0 el SAT valida que el nombre coincida **exactamente** con la constancia, que no incluye "S.A. de C.V.". Guardarlos por separado permite usar la razón social para facturar y mostrar el nombre completo ("FERRETERIA EL TORNILLO, S.A. DE C.V.") en documentos y en el footer.

> ⚠️ **Nota sobre "Uso CFDI":** en el SAT el uso CFDI es un dato del **receptor** de una factura, no del emisor. En la empresa se interpreta como el **uso CFDI predeterminado** cuando la empresa *recibe* facturas (de proveedores) o como valor sugerido. Ver PE-05.

**Campos sugeridos que no pediste** (pendientes de confirmar en PE-04):

| Campo | Por qué |
|---|---|
| Código postal fiscal | Obligatorio en CFDI 4.0 (domicilio fiscal y lugar de expedición) |
| Nombre comercial | El nombre que ve el público puede ser distinto de la razón social |
| Logo | Para notas de pedido impresas |

---

## 3. Catálogo Sucursales

| Campo | Tipo | Obligatorio | Validación | Ejemplo |
|---|---|---|---|---|
| **Empresa** | lista | Sí | Solo empresas activas | FERRLEON |
| **Abreviatura** | texto (máx. 10) | Sí | Mayúsculas, única **dentro de la empresa** | `CENTRO` |
| **Nombre** | texto (máx. 100) | Sí | Único dentro de la empresa | Sucursal Centro |
| **Encargado** | lista de usuarios | Sí | Usuario del admin **activo** y asignado a esta sucursal (D-24) | Juan Pérez |
| **Estatus** | lista | Sí | Activo / Inactivo | Activo |

Al guardar una sucursal nueva se crea automáticamente su almacén **A01 — Almacén principal**.

---

## 4. Almacenes y el almacén principal A01

| Campo | Tipo | Obligatorio | Validación | Ejemplo |
|---|---|---|---|---|
| **Sucursal** | lista | Sí | No cambia después de creado | CENTRO |
| **Código** | texto (máx. 10) | Sí | Mayúsculas, único **dentro de la sucursal**. `A01` reservado al principal | `A01` |
| **Nombre** | texto (máx. 100) | Sí | — | Almacén principal |
| **Principal** | sí/no | Sí | Exactamente uno por sucursal, y es el `A01` | Sí |
| **Estatus** | lista | Sí | Activo / Inactivo | Activo |

**Qué se puede y qué no se puede hacer con el A01:**

| Acción | ¿Permitida? |
|---|---|
| Cambiarle el nombre | ✅ |
| Cambiarle el código | ❌ siempre es `A01` |
| Quitarle la marca de principal | ❌ |
| Desactivarlo mientras la sucursal está activa | ❌ |
| Eliminarlo | ❌ (nada se elimina) |
| Crear almacenes adicionales (`A02`, `A03`…) | ✅ (D-23) |

---

## 5. Catálogos del SAT de apoyo

Se cargan una vez (semilla en la migración) y se actualizan si el SAT los cambia. **Verificar contra el catálogo vigente del Anexo 20 del SAT** antes de cargar.

### Régimen fiscal (`c_RegimenFiscal`)

| Clave | Descripción | Física | Moral |
|---|---|:---:|:---:|
| 601 | General de Ley Personas Morales | | ✅ |
| 603 | Personas Morales con Fines no Lucrativos | | ✅ |
| 605 | Sueldos y Salarios e Ingresos Asimilados a Salarios | ✅ | |
| 606 | Arrendamiento | ✅ | |
| 607 | Régimen de Enajenación o Adquisición de Bienes | ✅ | |
| 608 | Demás ingresos | ✅ | |
| 610 | Residentes en el Extranjero sin Establecimiento Permanente en México | ✅ | ✅ |
| 611 | Ingresos por Dividendos (socios y accionistas) | ✅ | |
| 612 | Personas Físicas con Actividades Empresariales y Profesionales | ✅ | |
| 614 | Ingresos por intereses | ✅ | |
| 615 | Régimen de los ingresos por obtención de premios | ✅ | |
| 616 | Sin obligaciones fiscales | ✅ | |
| 620 | Sociedades Cooperativas de Producción que optan por diferir sus ingresos | | ✅ |
| 621 | Incorporación Fiscal | ✅ | |
| 622 | Actividades Agrícolas, Ganaderas, Silvícolas y Pesqueras | | ✅ |
| 623 | Opcional para Grupos de Sociedades | | ✅ |
| 624 | Coordinados | | ✅ |
| 625 | Actividades Empresariales con ingresos a través de Plataformas Tecnológicas | ✅ | |
| 626 | Régimen Simplificado de Confianza (RESICO) | ✅ | ✅ |

Para una ferretería lo común es **601** (moral), **612** o **626** (física o moral).

### Uso CFDI (`c_UsoCFDI`): los más usados en una ferretería

| Clave | Descripción |
|---|---|
| G01 | Adquisición de mercancías |
| G03 | Gastos en general |
| I08 | Otra maquinaria y equipo |
| S01 | Sin efectos fiscales |
| CP01 | Pagos |

El catálogo completo se carga con su columna de aplicabilidad (física/moral) y se filtra igual que el régimen fiscal.

### Régimen capital (administrable, no es catálogo del SAT)

`S.A. de C.V.` · `S. de R.L. de C.V.` · `S.A.P.I. de C.V.` · `S.A.S. de C.V.` · `S.C.` · `A.C.` · `S.C. de R.L. de C.V.`. Se pueden agregar más desde el admin.

---

## 6. Requerimientos funcionales

### Empresa

| ID | Requerimiento |
|---|---|
| RF-E01 | El admin puede **listar** empresas con búsqueda por abreviatura, razón social o RFC, y filtro por estatus |
| RF-E02 | El admin puede **crear** y **editar** una empresa con los campos de la sección 2 |
| RF-E03 | Al elegir el **tipo de persona**, las listas de régimen fiscal y uso CFDI se filtran, y el régimen capital se muestra solo si es moral |
| RF-E04 | El RFC se valida en vivo (longitud según tipo de persona y formato), y se convierte a mayúsculas |
| RF-E05 | El admin puede **activar o desactivar** una empresa |
| RF-E06 | El admin puede administrar el catálogo de **régimen capital** |

### Sucursales

| ID | Requerimiento |
|---|---|
| RF-SU01 | El admin puede **listar** sucursales filtradas por empresa y estatus |
| RF-SU02 | El admin puede **crear** y **editar** sucursales (abreviatura, nombre, encargado, estatus) |
| RF-SU03 | Al crear una sucursal, el sistema crea en la **misma transacción** el almacén `A01 — Almacén principal` |
| RF-SU04 | El admin puede **activar o desactivar** una sucursal. Al desactivarla se desactivan también sus almacenes |
| RF-SU05 | El detalle de la sucursal muestra sus almacenes |

### Almacenes

| ID | Requerimiento |
|---|---|
| RF-AL01 | El admin puede **listar** los almacenes de una sucursal |
| RF-AL02 | El admin puede **renombrar** cualquier almacén, incluido el A01 |
| RF-AL03 | El admin puede **crear** almacenes adicionales con código propio (`A02`, `A03`…) |
| RF-AL04 | El admin puede **desactivar** almacenes que no sean el principal |
| RF-AL05 | El A01 se distingue visualmente (etiqueta "Principal") y sus acciones prohibidas no aparecen |

### Auditoría

| ID | Requerimiento |
|---|---|
| RF-EA01 | Cada alta, cambio o desactivación registra **quién y cuándo** (igual que el resto del admin, D-11) |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-E01 | **Nada se elimina**: empresas, sucursales y almacenes solo se desactivan |
| RN-E02 | Las abreviaturas y códigos se guardan en **mayúsculas**, sin espacios |
| RN-E03 | Abreviatura de empresa única en todo el sistema. Abreviatura y nombre de sucursal únicos **dentro de su empresa**. Código de almacén único **dentro de su sucursal** |
| RN-E04 | RFC único. Persona moral = 12 caracteres; física = 13 |
| RN-E05 | Régimen fiscal y uso CFDI deben ser **compatibles** con el tipo de persona |
| RN-E06 | Régimen capital solo para persona moral; si se cambia a física, se borra |
| RN-E07 | Toda sucursal tiene **exactamente un** almacén principal, con código `A01` |
| RN-E08 | El A01 no puede perder la marca de principal, cambiar de código ni desactivarse mientras su sucursal esté activa |
| RN-E09 | No se puede desactivar una empresa con sucursales activas (primero se desactivan las sucursales) |
| RN-E10 | No se puede crear una sucursal en una empresa inactiva, ni un almacén en una sucursal inactiva |
| RN-E11 | Un almacén con existencias mayores a 0 o pedidos pendientes no se puede desactivar |
| RN-E12 | Una venta (pedido) pertenece a **una sola sucursal** y solo aparta o descuenta de **almacenes de esa sucursal**. Una sucursal nunca vende existencias de otra |
| RN-E13 | Todo usuario del admin, **salvo el rol Administrador**, tiene **sucursal asignada**. Pedidos, existencias y movimientos se **filtran automáticamente** por su sucursal; el filtro lo aplica la API, no la pantalla. El Administrador ve todo sin filtros |
| RN-E14 | El encargado de una sucursal debe ser un usuario asignado a esa sucursal |
| RN-E15 | Si un producto no tiene existencias en una sucursal, se muestra **Agotado** en esa sucursal aunque otra sí tenga |

---

## 8. Modelo de datos

```mermaid
erDiagram
    EMPRESA ||--o{ SUCURSAL : tiene
    SUCURSAL ||--|{ ALMACEN : "tiene (mín. A01)"
    SAT_REGIMEN_FISCAL ||--o{ EMPRESA : clasifica
    SAT_USO_CFDI ||--o{ EMPRESA : "uso predeterminado"
    REGIMEN_CAPITAL |o--o{ EMPRESA : "solo moral"
    ADMIN_USER |o--o{ SUCURSAL : encargado
    SUCURSAL ||--o{ ADMIN_USER : "usuarios asignados"

    EMPRESA {
        bigint id PK
        varchar abreviatura UK
        varchar razon_social
        char tipo_persona "F | M"
        varchar rfc UK
        varchar regimen_fiscal FK
        bigint regimen_capital_id FK "null si F"
        varchar uso_cfdi FK
        smallint estatus "1 Activo, 0 Inactivo"
        timestamptz created_at
        bigint created_by
        timestamptz updated_at
        bigint updated_by
    }
    SUCURSAL {
        bigint id PK
        bigint empresa_id FK
        varchar abreviatura "UK con empresa_id"
        varchar nombre "UK con empresa_id"
        bigint encargado_user_id FK
        smallint estatus
    }
    ADMIN_USER {
        bigint id PK
        bigint sucursal_id FK "nuevo: sucursal asignada"
    }
    ALMACEN {
        bigint id PK
        bigint sucursal_id FK
        varchar codigo "UK con sucursal_id"
        varchar nombre
        boolean es_principal
        smallint estatus
    }
    SAT_REGIMEN_FISCAL {
        varchar clave PK "601"
        varchar descripcion
        boolean aplica_fisica
        boolean aplica_moral
        date vigencia_fin "null = vigente"
    }
    SAT_USO_CFDI {
        varchar clave PK "G03"
        varchar descripcion
        boolean aplica_fisica
        boolean aplica_moral
        date vigencia_fin
    }
    REGIMEN_CAPITAL {
        bigint id PK
        varchar abreviatura UK "S.A. de C.V."
        varchar descripcion
        boolean activo
    }
```

### Cómo se garantiza el A01 en la base de datos

La regla vive en el código de ASP.NET **y** en PostgreSQL, para que no se rompa ni con un error de programación ni con una edición directa en el panel de Supabase. El SQL es ilustrativo: se genera con las migraciones de EF Core (D-01, única fuente del esquema).

```sql
-- Un solo principal por sucursal, y el principal siempre es A01
CREATE UNIQUE INDEX ux_almacen_principal
    ON contenido.almacen (sucursal_id) WHERE es_principal;

ALTER TABLE contenido.almacen
    ADD CONSTRAINT ck_almacen_principal_a01
    CHECK (NOT es_principal OR codigo = 'A01'),
    ADD CONSTRAINT ck_almacen_codigo_mayus
    CHECK (codigo = upper(codigo));

-- Persona moral: 12; física: 13. Régimen capital solo para moral
ALTER TABLE contenido.empresa
    ADD CONSTRAINT ck_empresa_rfc
    CHECK ((tipo_persona = 'M' AND length(rfc) = 12)
        OR (tipo_persona = 'F' AND length(rfc) = 13)),
    ADD CONSTRAINT ck_empresa_capital_solo_moral
    CHECK (tipo_persona = 'M' OR regimen_capital_id IS NULL);

-- Al insertar una sucursal se crea su A01
CREATE FUNCTION contenido.fn_crear_almacen_principal() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO contenido.almacen (sucursal_id, codigo, nombre, es_principal, estatus)
    VALUES (NEW.id, 'A01', 'Almacén principal', true, 1);
    RETURN NEW;
END $$;

CREATE TRIGGER tr_sucursal_almacen_principal
    AFTER INSERT ON contenido.sucursal
    FOR EACH ROW EXECUTE FUNCTION contenido.fn_crear_almacen_principal();

-- El A01 no se borra ni pierde la marca de principal
CREATE FUNCTION contenido.fn_proteger_almacen_principal() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' AND OLD.es_principal THEN
        RAISE EXCEPTION 'El almacén principal A01 no se puede eliminar';
    END IF;
    IF TG_OP = 'UPDATE' AND OLD.es_principal
       AND (NOT NEW.es_principal OR NEW.codigo <> 'A01' OR NEW.sucursal_id <> OLD.sucursal_id) THEN
        RAISE EXCEPTION 'El almacén principal A01 no puede cambiar de código, sucursal ni dejar de ser principal';
    END IF;
    RETURN COALESCE(NEW, OLD);
END $$;

CREATE TRIGGER tr_almacen_proteger_principal
    BEFORE UPDATE OR DELETE ON contenido.almacen
    FOR EACH ROW EXECUTE FUNCTION contenido.fn_proteger_almacen_principal();
```

> En EF Core: el índice parcial con `HasIndex(a => a.SucursalId).IsUnique().HasFilter("es_principal")`, los `CHECK` con `ToTable(t => t.HasCheckConstraint(...))` y los triggers con `migrationBuilder.Sql(...)`. Como el trigger crea el A01, después de guardar la sucursal el servicio recarga sus almacenes.

---

## 9. Endpoints del admin

Todos bajo `/api/admin`, con la misma autenticación por cookie que el resto (RF-A01..04).

| Método | Ruta | Uso |
|---|---|---|
| GET | `/empresas?q=&estatus=` | Lista y búsqueda |
| GET | `/empresas/{id}` | Detalle |
| POST | `/empresas` | Alta |
| PUT | `/empresas/{id}` | Edición |
| PATCH | `/empresas/{id}/estatus` | Activar o desactivar |
| GET | `/empresas/{id}/sucursales?estatus=` | Sucursales de una empresa |
| POST | `/empresas/{id}/sucursales` | Alta de sucursal (crea A01) |
| PUT | `/sucursales/{id}` | Edición |
| PATCH | `/sucursales/{id}/estatus` | Activar o desactivar (en cascada a almacenes) |
| GET | `/sucursales/{id}/almacenes` | Almacenes |
| POST | `/sucursales/{id}/almacenes` | Almacén adicional *(si PE-03 = sí)* |
| PUT | `/almacenes/{id}` | Renombrar |
| PATCH | `/almacenes/{id}/estatus` | Activar o desactivar (no el A01) |
| GET | `/catalogos/sat/regimen-fiscal?tipoPersona=` | Lista filtrada |
| GET | `/catalogos/sat/uso-cfdi?tipoPersona=` | Lista filtrada |
| GET/POST/PUT | `/catalogos/regimen-capital` | Catálogo administrable |

Errores de validación con `400` y un mensaje por campo (FluentValidation). Violaciones de regla (por ejemplo, desactivar el A01) con `409 Conflict` y un mensaje claro.

---

## 10. Pantallas del admin

Nueva entrada en el menú lateral del admin: **Catálogos → Empresas · Sucursales · Régimen capital**.

```text
┌ Empresas ─────────────────────────────────────── [+ Nueva empresa] ┐
│ Buscar: [____________]   Estatus: [Activas ▾]                       │
├──────────┬──────────────────────────────┬──────────────┬───────────┤
│ Abrev.   │ Razón social                 │ RFC          │ Estatus   │
│ FERRLEON │ FERRETERIA EL TORNILLO       │ FTO150312AB1 │ ● Activa  │
└──────────┴──────────────────────────────┴──────────────┴───────────┘

┌ Sucursal: CENTRO — Sucursal Centro ─────────────────────────────────┐
│ Empresa: FERRLEON   Encargado: Juan Pérez   Estatus: ● Activa       │
│                                                                     │
│ Almacenes                                        [+ Nuevo almacén]  │
│  A01  Almacén principal   [Principal]  ● Activo   ✏️                 │
│  A02  Bodega patio                     ● Activo   ✏️  ⏻              │
└─────────────────────────────────────────────────────────────────────┘
```

---

## 11. Impacto en la tienda en línea

**Decisión (D-25, D-26):** cada sucursal tiene sus almacenes y **solo esa sucursal puede vender lo que hay en ellos**. Puede haber muchas sucursales, cada una con su `A01`, en ubicaciones distintas. Todo se **filtra automáticamente por la sucursal** del que vende.

### 11.1 Qué cambia en el modelo de la tienda

| Antes ([03](03-tienda-en-linea.md)) | Ahora |
|---|---|
| `PRODUCT.stock` y `PRODUCT.reserved`: una sola existencia | Tabla `EXISTENCIA (producto, almacén)`. El **producto** (nombre, foto, precio) es del catálogo general; la **existencia** es de cada almacén |
| `CUSTOMER_ORDER` sin sucursal | `CUSTOMER_ORDER.sucursal_id` (obligatorio) y `ORDER_ITEM.almacen_id` (de dónde se apartó) |
| `INVENTORY_MOVEMENT` por producto | Por producto **y almacén** |
| "Agotado" global | "Agotado" **en la sucursal elegida** (RN-E15) |
| `fn_crear_pedido(jsonb)` | Recibe la sucursal y aparta solo de sus almacenes: primero del `A01` y, si no alcanza, del siguiente por código (`A02`, `A03`…). Un renglón puede surtirse de dos almacenes (D-29) |
| Precio en `PRODUCT` | **Sin cambio:** mismo precio en todas las sucursales (D-30) |

```mermaid
erDiagram
    SUCURSAL ||--|{ ALMACEN : tiene
    PRODUCT ||--o{ EXISTENCIA : "existe en"
    ALMACEN ||--o{ EXISTENCIA : guarda
    SUCURSAL ||--o{ CUSTOMER_ORDER : vende
    CUSTOMER_ORDER ||--|{ ORDER_ITEM : contiene
    ALMACEN ||--o{ ORDER_ITEM : "surte"
    EXISTENCIA {
        bigint producto_id PK
        bigint almacen_id PK
        numeric stock
        numeric reserved "CHECK 0 <= reserved <= stock"
    }
    CUSTOMER_ORDER {
        bigint id PK
        bigint sucursal_id FK "nuevo"
    }
    ORDER_ITEM {
        bigint id PK
        bigint almacen_id FK "nuevo"
    }
```

**Disponible en una sucursal** = suma de `stock − reserved` de **todos sus almacenes activos** (D-29). Si un renglón se surte de dos almacenes, se guardan dos `ORDER_ITEM` con el mismo producto, uno por almacén, para que el movimiento de inventario quede exacto.

### 11.2 Filtro automático en el admin

```mermaid
flowchart LR
    U["Usuario inicia sesión"] --> C["Cookie con su sucursal_id"]
    C --> API["API ASP.NET<br/>filtro global de EF Core"]
    API --> P["Pedidos de su sucursal"]
    API --> X["Existencias de sus almacenes"]
    API --> M["Movimientos de sus almacenes"]
```

- La sucursal del usuario viaja como **claim** en la cookie de sesión.
- EF Core aplica un **filtro global** (`HasQueryFilter`) a pedidos, existencias y movimientos: aunque alguien manipule la URL o la petición, no puede ver ni tocar otra sucursal.
- **Excepción: el rol Administrador ve todo el sistema sin filtros** (D-28). En sus pantallas aparece un filtro opcional "Sucursal: Todas ▾" para consultar una en particular.
- Al crear un movimiento o marcar un pedido, la API valida que el almacén sea de la sucursal del usuario (`403` si no).
- Los catálogos generales (productos, categorías, empresa) se comparten; lo que se separa es **existencia y venta**.

### 11.3 Filtro en el sitio público

El cliente **no inicia sesión** (D-12), así que el sitio no sabe "su" sucursal. Regla (D-27):

| Sucursales activas | Qué ve el cliente |
|---|---|
| **1** | **No aparece selector.** Todo usa esa sucursal automáticamente |
| **2 o más** | Aparece en el menú **"Comprar en: Sucursal Centro ▾"**. La primera visita pide elegir; la elección se guarda en el navegador y se puede cambiar |

```text
Una sucursal:     [Logo]  Inicio  Productos  [🔍 Buscar]  🛒 3
Varias:           [Logo]  Inicio  Productos  [🔍 Buscar]  📍 Centro ▾  🛒 3
```

- Una vez elegida, la cuadrícula, el "Agotado", el carrito y el pedido usan **solo esa sucursal**.
- **Al cambiar de sucursal con productos en el carrito**, el carrito se revalida contra la nueva sucursal y avisa qué renglones no hay ahí.
- La sucursal elegida viaja en cada consulta (`/api/products?sucursal=CENTRO`) y en el pedido. El servidor valida que exista y esté activa.
- El sitio decide si muestra el selector consultando cuántas sucursales activas hay (cacheado junto con el resto de la página).

### 11.4 Roles y usuarios

**El Administrador ve todo y administra usuarios y roles** (D-28). Esto reemplaza el "un solo rol" de D-11:

| Rol | Sucursal | Qué ve | Quién lo crea |
|---|---|---|---|
| **Administrador** | Ninguna (todas) | Todo el sistema, sin filtros. Único que gestiona usuarios, roles, empresa y sucursales | Viene de fábrica; no se puede borrar ni quedar sin al menos un usuario activo |
| **Roles que crea el Administrador** (por ejemplo, Encargado, Vendedor, Almacenista) | Obligatoria | Solo su sucursal, y solo las pantallas y acciones que el rol permita | El Administrador |

```mermaid
erDiagram
    ROL ||--o{ ROL_PERMISO : tiene
    PERMISO ||--o{ ROL_PERMISO : "asignado en"
    ROL ||--o{ ADMIN_USER : "asignado a"
    SUCURSAL |o--o{ ADMIN_USER : "trabaja en (null = Administrador)"
    ROL {
        bigint id PK
        varchar nombre UK
        boolean es_sistema "true = Administrador"
        boolean activo
    }
    PERMISO {
        varchar clave PK "pedidos.ver, pedidos.marcar_pagado, inventario.ajustar..."
        varchar descripcion
    }
```

- Los **permisos** son una lista fija en el código (cada endpoint exige uno). Los **roles** son administrables: el Administrador los arma marcando permisos.
- En ASP.NET: políticas de autorización por permiso (`[Authorize(Policy = "pedidos.marcar_pagado")]`) y la lista de permisos del usuario en sus claims.
- Un usuario que no es Administrador **sin sucursal asignada** no puede iniciar sesión.

Esto también resuelve PT-04 (inventario compartido con el mostrador) si el mostrador registra sus ventas contra el mismo almacén.

---

## 12. Preguntas abiertas

Las decisiones siguientes quedaron cerradas por la revisión consolidada (`07-requerimientos-cerrados.md`).

| ID | Decisión corregida | Recomendación |
|---|---|---|
| PE-04 | Datos fiscales y operativos | Agregar CP fiscal, nombre comercial y logo a Empresa; dirección, teléfono, horario y mapa a Sucursal. |
| PE-07 | CFDI | Capturar datos fiscales en la versión 1; diferir certificados CSD, serie/folio y timbrado con PAC (D-45). |
| PE-12 | Zonas de entrega | Las zonas pertenecen a la sucursal que entrega (D-43). |
| PE-13 | Permisos | Implementar Administrador, Encargado, Vendedor y Almacenista con permisos backend (D-44). |
| PE-14 | Sucursales por usuario | Un usuario no Administrador pertenece exactamente a una sucursal en esta versión (D-44). |
```
