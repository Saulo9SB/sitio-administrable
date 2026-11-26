# Diccionario de datos y diagrama ER

## Introducción

Este documento describe el esquema de base de datos del proyecto **sitio-administrable** (esquema `doc_tmp` en PostgreSQL 11). Se genera a partir de las migraciones de Entity Framework Core aplicadas a una base de datos real; el archivo fuente único de verdad es `esquema.txt`, extraído con consultas sobre `information_schema` y `pg_catalog` (ver sección *Cómo regenerar este documento* al final).

### Convenciones observadas en el esquema

- **Nomenclatura**: `snake_case` para tablas, columnas, índices, restricciones y funciones.
- **Identificadores**: claves primarias `uuid` (salvo tablas de catálogo SAT y `audit_log`, `codigo_postal`, `movimiento_inventario`, `historial_pedido` que usan `bigint`/`smallint`/`int`).
- **Auditoría**: columnas `created_at` (`timestamp with time zone`, `NOT NULL`), `updated_at` (`timestamp with time zone`, `NOT NULL`), `updated_by` (`character varying(100)`, `NOT NULL`) en casi todas las tablas de negocio.
- **Estados**: columnas de texto en minúsculas con `CHECK` que enumera los valores permitidos (p. ej. `estado` en `pedido`, `categoria`, `producto`).
- **Borrado lógico**: columna booleana `activo` / `activa` (según género de la tabla) en lugar de `deleted_at`.
- **Nombres únicos normalizados**: función `normalizar_nombre(texto text)` usada en índices únicos parciales (`WHERE activa` / `WHERE estado <> 'inactivo'`) para evitar duplicados case-insensitive y sin acentos.
- **PostgreSQL 11**: sin columnas generadas ni funciones de PG 12+; los triggers y funciones PL/pgSQL implementan reglas complejas.
- **Esquema**: todas las tablas residen en `doc_tmp`.

---

## Diagramas ER (Mermaid)

> **Nota**: Solo se muestran las claves primarias (PK), claves foráneas (FK) y 3–6 columnas representativas por entidad. Las relaciones corresponden **exclusivamente** a restricciones `FOREIGN KEY` (tipo `f` en `esquema.txt`).

### 1. Empresa y sucursales

```mermaid
erDiagram
    EMPRESA {
        uuid id PK
        varchar(254) razon_social
        varchar(13) rfc
        varchar(3) regimen_fiscal
        varchar(4) uso_cfdi
        uuid regimen_capital_id FK
    }
    REGIMEN_CAPITAL {
        uuid id PK
        varchar(30) abreviatura
        varchar(120) descripcion
    }
    SUCURSAL {
        uuid id PK
        uuid empresa_id FK
        varchar(100) nombre
        varchar(10) abreviatura
        varchar(5) codigo_postal
        uuid encargado_id FK
    }
    ALMACEN {
        uuid id PK
        uuid sucursal_id FK
        varchar(10) codigo
        varchar(100) nombre
        boolean es_principal
    }

    EMPRESA ||--o{ REGIMEN_CAPITAL : "regimen_capital_id"
    EMPRESA ||--o{ SUCURSAL : "empresa_id"
    SUCURSAL ||--o{ ALMACEN : "sucursal_id"
    SUCURSAL }|--|| USUARIO : "encargado_id"
```

### 2. Seguridad y usuarios

```mermaid
erDiagram
    USUARIO {
        uuid id PK
        varchar(256) user_name
        varchar(256) email
        varchar(100) nombre
        uuid rol_id FK
        uuid sucursal_id FK
        boolean activo
    }
    ROL {
        uuid id PK
        varchar(60) nombre
        boolean es_sistema
        boolean activo
    }
    PERMISO {
        varchar(60) clave PK
        varchar(200) descripcion
    }
    ROL_PERMISO {
        uuid rol_id PK,FK
        varchar(60) permiso PK,FK
    }
    USUARIO_CLAIM {
        int id PK
        uuid user_id FK
        text claim_type
        text claim_value
    }
    USUARIO_LOGIN {
        text login_provider PK
        text provider_key PK
        uuid user_id FK
    }
    USUARIO_TOKEN {
        uuid user_id PK,FK
        text login_provider PK
        text name PK
        text value
    }

    USUARIO }|--|| ROL : "rol_id"
    USUARIO }|--o| SUCURSAL : "sucursal_id"
    ROL ||--o{ ROL_PERMISO : "rol_id"
    PERMISO ||--o{ ROL_PERMISO : "permiso"
    USUARIO ||--o{ USUARIO_CLAIM : "user_id"
    USUARIO ||--o{ USUARIO_LOGIN : "user_id"
    USUARIO ||--o{ USUARIO_TOKEN : "user_id"
```

### 3. Contenido del sitio y tema

```mermaid
erDiagram
    SECTION {
        uuid id PK
        integer sort_order
        varchar(20) layout
        boolean is_visible
        varchar(120) title
        varchar(2000) description
    }
    SECTION_IMAGE {
        uuid id PK
        uuid section_id FK
        integer sort_order
        varchar(300) image_key
        varchar(150) alt_text
        integer width
        integer height
        varchar(300) caption
    }
    SITE_SETTINGS {
        smallint id PK
        varchar(120) title
        varchar(1000) objective
        varchar(300) hero_image_key
        varchar(150) hero_image_alt
    }
    FOOTER_SETTINGS {
        smallint id PK
        varchar(200) address
        varchar(254) email
        varchar(10) phone
        varchar(500) maps_url
        varchar(15) whatsapp_number
        varchar(200) whatsapp_message
        text privacy_notice
        varchar(120) copyright_name
        varchar(160) tagline
        varchar(200) business_hours
    }
    SOCIAL_LINK {
        uuid id PK
        varchar(20) network
        varchar(500) url
        integer sort_order
        boolean is_visible
        varchar(40) label
    }
    PALETA_TEMA {
        uuid id PK
        varchar(40) clave
        varchar(60) nombre
        char(7) color_marca
        char(7) color_acento
        boolean es_predefinida
        integer orden
    }
    TEMA_CONFIGURACION {
        smallint id PK
        uuid paleta_id FK
        char(7) color_marca
        char(7) color_acento
        varchar(300) logo_clave
        varchar(150) logo_alt
    }

    SECTION ||--o{ SECTION_IMAGE : "section_id"
    TEMA_CONFIGURACION }|--|| PALETA_TEMA : "paleta_id"
```

### 4. Catálogo de productos

```mermaid
erDiagram
    PRODUCTO {
        uuid id PK
        varchar(8) sku
        varchar(120) nombre
        varchar(120) slug
        varchar(20) estado
        numeric precio
        varchar(8) clave_prod_serv FK
        varchar(2) objeto_impuesto
        numeric tasa_iva
        uuid unidad_medida_id FK
        boolean vender_en_linea
    }
    CATEGORIA {
        uuid id PK
        varchar(80) nombre
        varchar(80) slug
        boolean activa
        boolean mostrar_en_menu
        integer orden
        varchar(8) clave_prod_serv_sugerida FK
        varchar(2) objeto_impuesto_sugerido
        numeric tasa_iva_sugerida
        uuid unidad_medida_sugerida_id FK
    }
    MARCA {
        uuid id PK
        varchar(80) nombre
        varchar(80) slug
        boolean activa
        integer orden
        varchar(300) logo_clave
        varchar(150) logo_alt
    }
    UNIDAD_MEDIDA {
        uuid id PK
        varchar(10) clave
        varchar(50) nombre
        varchar(10) abreviatura
        varchar(3) clave_unidad_sat FK
        boolean acepta_decimales
        smallint decimales
        numeric cantidad_minima
        numeric incremento
    }
    PRODUCTO_CATEGORIA {
        uuid producto_id PK,FK
        uuid categoria_id PK,FK
        boolean es_principal
    }
    PRODUCTO_MARCA {
        uuid producto_id PK,FK
        uuid marca_id PK,FK
        integer orden
    }
    PRODUCTO_IMAGEN {
        uuid id PK
        uuid producto_id FK
        integer orden
        varchar(300) imagen_clave
        varchar(150) texto_alternativo
        integer ancho
        integer alto
        boolean es_principal
    }
    SAT_CLAVE_PROD_SERV {
        varchar(8) clave PK
        varchar(1000) descripcion
        boolean activa
    }
    SAT_CLAVE_UNIDAD {
        varchar(3) clave PK
        varchar(100) nombre
        varchar(20) simbolo
        boolean activa
    }

    PRODUCTO }|--|| SAT_CLAVE_PROD_SERV : "clave_prod_serv"
    PRODUCTO }|--o| UNIDAD_MEDIDA : "unidad_medida_id"
    PRODUCTO }|--o{ PRODUCTO_CATEGORIA : "producto_id"
    CATEGORIA }|--o{ PRODUCTO_CATEGORIA : "categoria_id"
    PRODUCTO }|--o{ PRODUCTO_MARCA : "producto_id"
    MARCA }|--o{ PRODUCTO_MARCA : "marca_id"
    PRODUCTO ||--o{ PRODUCTO_IMAGEN : "producto_id"
    CATEGORIA }|--o| SAT_CLAVE_PROD_SERV : "clave_prod_serv_sugerida"
    CATEGORIA }|--o| UNIDAD_MEDIDA : "unidad_medida_sugerida_id"
    UNIDAD_MEDIDA }|--|| SAT_CLAVE_UNIDAD : "clave_unidad_sat"
```

### 5. Inventario

```mermaid
erDiagram
    EXISTENCIA {
        uuid producto_id PK,FK
        uuid almacen_id PK,FK
        numeric stock
        numeric reservado
        numeric minimo
    }
    MOVIMIENTO_INVENTARIO {
        bigint id PK
        uuid producto_id FK
        uuid almacen_id FK
        uuid sucursal_id FK
        varchar(20) tipo
        numeric cantidad
        varchar(200) motivo
        uuid pedido_id FK
        varchar(100) usuario
    }
    LINEA_SUMINISTRO {
        uuid id PK
        uuid linea_id FK
        uuid almacen_id FK
        numeric cantidad
    }
    ALMACEN {
        uuid id PK
        uuid sucursal_id FK
        varchar(10) codigo
        varchar(100) nombre
        boolean es_principal
    }
    SUCURSAL {
        uuid id PK
        uuid empresa_id FK
        varchar(100) nombre
    }
    LINEA_PEDIDO {
        uuid id PK
        uuid pedido_id FK
        uuid producto_id FK
        varchar(20) sku
        varchar(200) nombre
        numeric cantidad
        numeric precio_unitario
        numeric subtotal
        varchar(10) unidad
        varchar(8) clave_prod_serv
    }

    EXISTENCIA }|--|| PRODUCTO : "producto_id"
    EXISTENCIA }|--|| ALMACEN : "almacen_id"
    MOVIMIENTO_INVENTARIO }|--|| PRODUCTO : "producto_id"
    MOVIMIENTO_INVENTARIO }|--|| ALMACEN : "almacen_id"
    MOVIMIENTO_INVENTARIO }|--|| SUCURSAL : "sucursal_id"
    MOVIMIENTO_INVENTARIO }|--o| PEDIDO : "pedido_id"
    LINEA_SUMINISTRO }|--|| LINEA_PEDIDO : "linea_id"
    LINEA_SUMINISTRO }|--|| ALMACEN : "almacen_id"
```

### 6. Clientes

```mermaid
erDiagram
    CLIENTE {
        uuid id PK
        varchar(150) nombre
        varchar(13) rfc
        varchar(3) regimen_fiscal FK
        varchar(4) uso_cfdi FK
        varchar(20) tipo_persona
        uuid regimen_capital_id FK
        uuid tipo_venta_id FK
        boolean es_generico
        boolean datos_por_revisar
        varchar(100) calle
        varchar(20) no_exterior
        varchar(20) no_interior
        varchar(200) colonia
        char(5) codigo_postal
        varchar(120) ciudad
        varchar(60) estado
        char(3) pais
        char(10) telefono
        varchar(254) razon_social
    }
    CLIENTE_CONTACTO {
        uuid id PK
        uuid cliente_id FK
        varchar(150) nombre
        varchar(254) correo
        char(10) telefono
        varchar(20) estado
        boolean es_principal
        boolean recibe_facturas
        boolean activo
    }
    TIPO_VENTA {
        uuid id PK
        varchar(10) clave
        varchar(60) nombre
        boolean es_credito
        integer dias_credito
        char(3) metodo_pago_sat
        char(2) forma_pago_sat
        boolean activo
    }
    REGIMEN_CAPITAL {
        uuid id PK
        varchar(30) abreviatura
        varchar(120) descripcion
        boolean activo
    }
    SAT_REGIMEN_FISCAL {
        varchar(3) clave PK
        varchar(200) descripcion
        boolean aplica_fisica
        boolean aplica_moral
    }
    SAT_USO_CFDI {
        varchar(4) clave PK
        varchar(200) descripcion
        boolean aplica_fisica
        boolean aplica_moral
    }

    CLIENTE }|--o| REGIMEN_CAPITAL : "regimen_capital_id"
    CLIENTE }|--|| SAT_REGIMEN_FISCAL : "regimen_fiscal"
    CLIENTE }|--|| SAT_USO_CFDI : "uso_cfdi"
    CLIENTE }|--|| TIPO_VENTA : "tipo_venta_id"
    CLIENTE ||--o{ CLIENTE_CONTACTO : "cliente_id"
```

### 7. Pedidos y pagos

```mermaid
erDiagram
    PEDIDO {
        uuid id PK
        bigint folio
        varchar(64) token
        uuid cliente_id FK
        varchar(150) cliente_nombre
        char(10) cliente_telefono
        varchar(254) cliente_correo
        uuid sucursal_id FK
        uuid zona_entrega_id FK
        varchar(30) tipo_entrega
        varchar(30) estado_entrega
        varchar(30) estado_pago
        varchar(30) metodo_pago
        numeric subtotal
        numeric envio
        numeric total
        boolean requiere_factura
        jsonb datos_factura
        jsonb direccion_entrega
        timestamp expires_at
        timestamp paid_at
        varchar(500) notas
    }
    LINEA_PEDIDO {
        uuid id PK
        uuid pedido_id FK
        uuid producto_id FK
        varchar(20) sku
        varchar(200) nombre
        numeric cantidad
        numeric precio_unitario
        numeric subtotal
        varchar(10) unidad
        varchar(8) clave_prod_serv
    }
    PAGO {
        uuid id PK
        uuid pedido_id FK
        varchar(30) metodo
        varchar(30) proveedor
        varchar(100) proveedor_pago_id
        varchar(30) estado
        numeric monto
        varchar(100) referencia
        jsonb raw
        varchar(100) usuario
    }
    REEMBOLSO {
        uuid id PK
        uuid pago_id FK
        numeric monto
        varchar(200) motivo
        varchar(100) proveedor_reembolso_id
        varchar(100) usuario
    }
    HISTORIAL_PEDIDO {
        bigint id PK
        uuid pedido_id FK
        varchar(20) campo
        varchar(30) valor_anterior
        varchar(30) valor_nuevo
        varchar(200) motivo
        varchar(100) usuario
    }
    ZONA_ENTREGA {
        uuid id PK
        uuid sucursal_id FK
        varchar(80) nombre
        numeric costo
        numeric minimo_compra
        boolean activa
    }
    ZONA_ENTREGA_CP {
        uuid id PK
        uuid zona_id FK
        char(5) cp
        varchar(200) colonia
    }
    METODO_PAGO {
        varchar(30) clave PK
        varchar(60) nombre
        integer orden
        integer vencimiento_minutos
        boolean activo
    }
    STORE_SETTINGS {
        smallint id PK
        boolean tienda_abierta
        varchar(200) mensaje_cerrada
        integer limite_pedidos_por_ip
        numeric umbral_pocas_existencias
        varchar(15) whatsapp_pedidos
        varchar(60) spei_banco
        char(18) spei_clabe
        varchar(120) spei_titular
    }

    PEDIDO }|--o| CLIENTE : "cliente_id"
    PEDIDO }|--|| SUCURSAL : "sucursal_id"
    PEDIDO }|--o| ZONA_ENTREGA : "zona_entrega_id"
    PEDIDO ||--o{ LINEA_PEDIDO : "pedido_id"
    PEDIDO ||--o{ PAGO : "pedido_id"
    PEDIDO ||--o{ HISTORIAL_PEDIDO : "pedido_id"
    PAGO ||--o{ REEMBOLSO : "pago_id"
    ZONA_ENTREGA }|--|| SUCURSAL : "sucursal_id"
    ZONA_ENTREGA ||--o{ ZONA_ENTREGA_CP : "zona_id"
    LINEA_PEDIDO }|--|| PRODUCTO : "producto_id"
    PAGO }|--o| METODO_PAGO : "metodo"
```

### 8. Catálogos SAT y códigos postales

```mermaid
erDiagram
    SAT_CLAVE_PROD_SERV {
        varchar(8) clave PK
        varchar(1000) descripcion
        boolean activa
    }
    SAT_CLAVE_UNIDAD {
        varchar(3) clave PK
        varchar(100) nombre
        varchar(20) simbolo
        boolean activa
    }
    SAT_REGIMEN_FISCAL {
        varchar(3) clave PK
        varchar(200) descripcion
        boolean aplica_fisica
        boolean aplica_moral
    }
    SAT_USO_CFDI {
        varchar(4) clave PK
        varchar(200) descripcion
        boolean aplica_fisica
        boolean aplica_moral
    }
    SAT_REGIMEN_FISCAL_USO_CFDI {
        varchar(3) regimen_fiscal_clave PK,FK
        varchar(4) uso_cfdi_clave PK,FK
    }
    CODIGO_POSTAL {
        bigint id PK
        char(5) cp
        varchar(200) asentamiento
        varchar(60) tipo_asentamiento
        varchar(120) municipio
        varchar(120) ciudad
        varchar(60) estado
    }

    SAT_REGIMEN_FISCAL_USO_CFDI }|--|| SAT_REGIMEN_FISCAL : "regimen_fiscal_clave"
    SAT_REGIMEN_FISCAL_USO_CFDI }|--|| SAT_USO_CFDI : "uso_cfdi_clave"
```

---

## Diccionario de datos por dominio

> En cada tabla: **Columna | Tipo | Nulo | Default | Descripción** (deducida del nombre y restricciones).  
> Debajo: **Reglas** (PK, únicos, CHECK, triggers).  
> Si una descripción no es evidente: "(sin descripción)".

---

### Dominio: Empresa y sucursales

#### `empresa`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK de la empresa |
| razon_social | varchar(254) | NO | | Razón social (mayúsculas, sin espacios extremos) |
| nombre_comercial | varchar(120) | SÍ | | Nombre comercial opcional |
| rfc | varchar(13) | NO | | RFC (formato SAT, 12/13 chars según persona) |
| regimen_fiscal | varchar(3) | NO | | Clave SAT de régimen fiscal |
| uso_cfdi | varchar(4) | NO | | Clave SAT de uso CFDI |
| tipo_persona | varchar(20) | NO | | 'fisica' o 'moral' |
| regimen_capital_id | uuid | SÍ | | FK a regimen_capital (solo si moral) |
| abreviatura | varchar(10) | NO | | Código alfanumérico único (A-Z0-9) |
| codigo_postal_fiscal | char(5) | NO | | CP fiscal (5 dígitos) |
| logo_clave | varchar(300) | SÍ | | Clave/URL del logo |
| logo_alt | varchar(150) | SÍ | | Texto alternativo del logo (5-150 chars) |
| activa | boolean | NO | | Borrado lógico |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_empresa` (id)
- FK: `fk_empresa_regimenes_capital_regimen_capital_id` → `regimen_capital(id)` RESTRICT
- FK: `fk_empresa_sat_regimen_fiscal_regimen_fiscal` → `sat_regimen_fiscal(clave)` RESTRICT
- FK: `fk_empresa_sat_uso_cfdi_uso_cfdi` → `sat_uso_cfdi(clave)` RESTRICT
- Únicos: `ix_empresa_rfc` (rfc), `ix_empresa_abreviatura` (abreviatura)
- CHECK: `ck_empresa_rfc_formato` (patrón RFC), `ck_empresa_rfc` (longitud 12 moral / 13 física), `ck_empresa_tipo_persona` (fisica/moral), `ck_empresa_abreviatura` (A-Z0-9 1-10), `ck_empresa_codigo_postal` (5 dígitos), `ck_empresa_razon_social` (mayúsculas, trim, 1-254), `ck_empresa_nombre_comercial` (trim, ≤120), `ck_empresa_logo_clave` (trim, ≤300), `ck_empresa_logo_alt` (trim, 5-150), `ck_empresa_logo_con_alt` (logo_clave y logo_alt ambos NULL o ambos NOT NULL), `ck_empresa_capital_solo_moral` (regimen_capital_id solo si moral)
- Trigger: `tg_empresa_datos_fiscales` BEFORE INSERT/UPDATE (valida datos fiscales vía función `validar_datos_fiscales_empresa`)

#### `regimen_capital`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| abreviatura | varchar(30) | NO | | Clave normalizada única |
| descripcion | varchar(120) | NO | | Descripción |
| orden | integer | NO | | Orden de presentación |
| activo | boolean | NO | | Borrado lógico |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_regimen_capital` (id)
- Único: `ux_regimen_capital_abreviatura` (normalizar_nombre(abreviatura))
- CHECK: `ck_regimen_capital_abreviatura` (trim, 1-30), `ck_regimen_capital_descripcion` (trim, 1-120), `ck_regimen_capital_orden` (≥0)

#### `sucursal`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| empresa_id | uuid | NO | | FK a empresa |
| nombre | varchar(100) | NO | | Nombre (trim, 1-100) |
| abreviatura | varchar(10) | NO | | Código alfanumérico (A-Z0-9) |
| direccion | varchar(200) | SÍ | | Dirección (trim, ≤200) |
| codigo_postal | char(5) | SÍ | | CP (5 dígitos) |
| ciudad | varchar(120) | SÍ | | (sin descripción) |
| estado | varchar(60) | SÍ | | (sin descripción) |
| telefono | varchar(10) | SÍ | | 10 dígitos |
| horario | varchar(200) | SÍ | | Horario (trim, ≤200) |
| mapa_url | varchar(500) | SÍ | | URL HTTPS |
| encargado_id | uuid | SÍ | | FK a usuario |
| activa | boolean | NO | | Borrado lógico |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_sucursal` (id)
- FK: `fk_sucursal_empresa_empresa_id` → `empresa(id)` RESTRICT
- FK: `fk_sucursal_usuario_encargado_id` → `usuario(id)` RESTRICT
- Únicos: `ix_sucursal_empresa_id_abreviatura` (empresa_id, abreviatura), `ux_sucursal_empresa_nombre` (empresa_id, normalizar_nombre(nombre))
- CHECK: `ck_sucursal_nombre` (trim, 1-100), `ck_sucursal_abreviatura` (A-Z0-9 1-10), `ck_sucursal_direccion` (trim, ≤200), `ck_sucursal_codigo_postal` (5 dígitos), `ck_sucursal_telefono` (10 dígitos), `ck_sucursal_horario` (trim, ≤200), `ck_sucursal_mapa_url` (HTTPS, ≤500)
- Trigger: `tg_sucursal_crear_a01` AFTER INSERT (crea almacén principal A01 vía `crear_almacen_principal`)

#### `almacen`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| sucursal_id | uuid | NO | | FK a sucursal |
| codigo | varchar(10) | NO | | Código alfanumérico (A-Z0-9) |
| nombre | varchar(100) | NO | | Nombre (trim, 1-100) |
| es_principal | boolean | NO | | Indica almacén principal (código = 'A01') |
| activo | boolean | NO | | Borrado lógico |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_almacen` (id)
- FK: `fk_almacen_sucursales_sucursal_id` → `sucursal(id)` RESTRICT
- Únicos: `ix_almacen_sucursal_id_codigo` (sucursal_id, codigo), `ux_almacen_principal` (sucursal_id WHERE es_principal)
- CHECK: `ck_almacen_codigo` (A-Z0-9 1-10), `ck_almacen_nombre` (trim, 1-100), `ck_almacen_principal_a01` (es_principal ⇔ codigo='A01')
- Triggers: `tg_almacen_proteger` BEFORE DELETE/UPDATE (función `proteger_almacen`)

---

### Dominio: Seguridad y usuarios

#### `usuario`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| user_name | varchar(256) | SÍ | | Nombre de usuario (normalizado en normalized_user_name) |
| normalized_user_name | varchar(256) | SÍ | | user_name normalizado (único) |
| email | varchar(256) | SÍ | | Email (normalizado en normalized_email) |
| normalized_email | varchar(256) | SÍ | | Email normalizado |
| email_confirmed | boolean | NO | | Email verificado |
| password_hash | text | SÍ | | Hash de contraseña |
| security_stamp | text | SÍ | | Sello de seguridad |
| concurrency_stamp | text | SÍ | | Sello de concurrencia |
| phone_number | text | SÍ | | Teléfono |
| phone_number_confirmed | boolean | NO | | Teléfono verificado |
| two_factor_enabled | boolean | NO | | 2FA habilitado |
| lockout_end | timestamptz | SÍ | | Fin de bloqueo |
| lockout_enabled | boolean | NO | | Bloqueo habilitado |
| access_failed_count | integer | NO | | Intentos fallidos |
| nombre | varchar(100) | NO | | Nombre completo (trim, 1-100) |
| rol_id | uuid | NO | | FK a rol |
| sucursal_id | uuid | SÍ | | FK a sucursal (opcional) |
| activo | boolean | NO | | Usuario activo |
| debe_cambiar_contrasena | boolean | NO | false | Forzar cambio de contraseña |
| ultimo_acceso | timestamptz | SÍ | | Último login |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_usuario` (id)
- FK: `fk_usuario_rol_rol_id` → `rol(id)` RESTRICT
- FK: `fk_usuario_sucursal_sucursal_id` → `sucursal(id)` RESTRICT
- Únicos: `UserNameIndex` (normalized_user_name), `EmailIndex` (normalized_email)
- CHECK: `ck_usuario_nombre` (trim, 1-100)
- Trigger: `tg_usuario_sucursal` BEFORE INSERT/UPDATE (función `validar_sucursal_usuario`)

#### `rol`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| nombre | varchar(60) | NO | | Nombre (trim, 1-60) |
| es_sistema | boolean | NO | | Rol de sistema (protegido) |
| activo | boolean | NO | | Activo |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_rol` (id)
- Único: `ux_rol_nombre` (normalizar_nombre(nombre))
- CHECK: `ck_rol_nombre` (trim, 1-60)
- Trigger: `tg_rol_sistema` BEFORE INSERT/UPDATE/DELETE (función `proteger_rol_sistema`)

#### `permiso`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| clave | varchar(60) | NO | | PK, formato 'recurso.accion' |
| descripcion | varchar(200) | NO | | Descripción (trim, 1-200) |

**Reglas**
- PK: `pk_permiso` (clave)
- CHECK: `ck_permiso_clave` (patrón 'recurso.accion'), `ck_permiso_nombre` (trim, 1-200)

#### `rol_permiso`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| rol_id | uuid | NO | | PK, FK a rol |
| permiso | varchar(60) | NO | | PK, FK a permiso |

**Reglas**
- PK: `pk_rol_permiso` (rol_id, permiso)
- FK: `fk_rol_permiso_rol_rol_id` → `rol(id)` CASCADE
- FK: `fk_rol_permiso_permiso_permiso` → `permiso(clave)` RESTRICT

#### `usuario_claim`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | integer | NO | | PK (serial) |
| user_id | uuid | NO | | FK a usuario |
| claim_type | text | SÍ | | Tipo de claim |
| claim_value | text | SÍ | | Valor de claim |

**Reglas**
- PK: `pk_usuario_claim` (id)
- FK: `fk_usuario_claim_usuario_user_id` → `usuario(id)` CASCADE

#### `usuario_login`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| login_provider | text | NO | | PK parte 1 |
| provider_key | text | NO | | PK parte 2 |
| provider_display_name | text | SÍ | | Nombre visible del proveedor |
| user_id | uuid | NO | | FK a usuario |

**Reglas**
- PK: `pk_usuario_login` (login_provider, provider_key)
- FK: `fk_usuario_login_usuario_user_id` → `usuario(id)` CASCADE

#### `usuario_token`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| user_id | uuid | NO | | PK parte 1, FK a usuario |
| login_provider | text | NO | | PK parte 2 |
| name | text | NO | | PK parte 3 |
| value | text | SÍ | | Valor del token |

**Reglas**
- PK: `pk_usuario_token` (user_id, login_provider, name)
- FK: `fk_usuario_token_usuario_user_id` → `usuario(id)` CASCADE

---

### Dominio: Contenido del sitio y tema

#### `section`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| sort_order | integer | NO | | Orden único (>0) |
| layout | varchar(20) | NO | 'grid' | 'grid', 'carousel', 'alternating' |
| is_visible | boolean | NO | false | Visible en público |
| title | varchar(120) | SÍ | | Título (trim, ≤120) |
| description | varchar(2000) | SÍ | | Descripción (trim, ≤2000) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_section` (id)
- Único: `uq_section_sort_order` (sort_order) DEFERRABLE
- CHECK: `ck_section_sort_order` (>0), `ck_section_layout` (valores permitidos), `ck_section_title` (trim, ≤120), `ck_section_description` (trim, ≤2000)

#### `section_image`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| section_id | uuid | NO | | FK a section |
| sort_order | integer | NO | | Orden único por sección (>0) |
| image_key | varchar(300) | NO | | Clave/URL imagen (trim, 1-300) |
| alt_text | varchar(150) | NO | | Texto alternativo (trim, 5-150) |
| width | integer | NO | | Ancho (>0) |
| height | integer | NO | | Alto (>0) |
| caption | varchar(300) | SÍ | | Pie de foto (trim, ≤300) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_section_image` (id)
- FK: `fk_section_image_section_section_id` → `section(id)` CASCADE
- Únicos: `uq_section_image_section_id_sort_order` (section_id, sort_order) DEFERRABLE
- CHECK: `ck_section_image_sort_order` (>0), `ck_section_image_image_key` (trim, 1-300), `ck_section_image_alt_text` (trim, 5-150), `ck_section_image_caption` (trim, ≤300), `ck_section_image_dimensiones` (width>0, height>0)
- Trigger: `tg_section_image_maximo` BEFORE INSERT/UPDATE (función `limitar_imagenes_seccion`)

#### `site_settings`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | smallint | NO | | PK (singleton = 1) |
| title | varchar(120) | NO | | Título sitio (trim, 3-120) |
| objective | varchar(1000) | NO | | Objetivo (trim, 10-1000) |
| hero_image_key | varchar(300) | SÍ | | Imagen hero (trim, ≤300) |
| hero_image_alt | varchar(150) | SÍ | | Alt hero (trim, 5-150) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_site_settings` (id)
- CHECK: `ck_site_settings_singleton` (id=1), `ck_site_settings_title` (trim, 3-120), `ck_site_settings_objective` (trim, 10-1000), `ck_site_settings_hero_image_key` (trim, ≤300), `ck_site_settings_hero_image_alt` (trim, 5-150), `ck_site_settings_hero_con_alt` (hero_image_key y hero_image_alt ambos NULL o ambos NOT NULL)
- Trigger: `tg_site_settings_no_borrar` BEFORE DELETE (función `impedir_borrar_registro_unico`)

#### `footer_settings`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | smallint | NO | | PK (singleton = 1) |
| address | varchar(200) | SÍ | | Dirección (trim, ≤200) |
| email | varchar(254) | SÍ | | Email válido |
| phone | varchar(10) | SÍ | | Teléfono 10 dígitos |
| maps_url | varchar(500) | SÍ | | URL HTTPS maps |
| whatsapp_number | varchar(15) | SÍ | | WhatsApp (1-9 + 10-14 dígitos) |
| whatsapp_message | varchar(200) | SÍ | | Mensaje (trim, ≤200) |
| privacy_notice | text | SÍ | | Aviso privacidad (trim, ≤50000) |
| copyright_name | varchar(120) | SÍ | | Copyright (trim, ≤120) |
| tagline | varchar(160) | SÍ | | Eslogan (trim, ≤160) |
| business_hours | varchar(200) | SÍ | | Horario (trim, ≤200) |
| logo_image_key | varchar(300) | SÍ | | Logo (trim, ≤300) |
| logo_alt | varchar(150) | SÍ | | Alt logo (trim, 5-150) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_footer_settings` (id)
- CHECK: `ck_footer_settings_singleton` (id=1), `ck_footer_settings_address` (trim, ≤200), `ck_footer_settings_email` (formato email, ≤254), `ck_footer_settings_phone` (10 dígitos), `ck_footer_settings_maps_url` (HTTPS, ≤500), `ck_footer_settings_whatsapp_number` (patrón), `ck_footer_settings_whatsapp_message` (trim, ≤200), `ck_footer_settings_whatsapp_mensaje_con_numero` (mensaje ⇒ número), `ck_footer_settings_privacy_notice` (trim, ≤50000), `ck_footer_settings_copyright_name` (trim, ≤120), `ck_footer_settings_tagline` (trim, ≤160), `ck_footer_settings_business_hours` (trim, ≤200), `ck_footer_settings_logo_image_key` (trim, ≤300), `ck_footer_settings_logo_alt` (trim, 5-150), `ck_footer_settings_logo_con_alt` (logo_image_key y logo_alt ambos NULL o ambos NOT NULL)
- Trigger: `tg_footer_settings_no_borrar` BEFORE DELETE (función `impedir_borrar_registro_unico`)

#### `social_link`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| network | varchar(20) | NO | | Red: facebook, instagram, tiktok, youtube, linkedin, x, otra |
| url | varchar(500) | NO | | URL HTTPS |
| sort_order | integer | NO | | Orden único (>0) |
| is_visible | boolean | NO | | Visible |
| label | varchar(40) | SÍ | | Etiqueta (requerida si network='otra') |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_social_link` (id)
- Únicos: `uq_social_link_sort_order` (sort_order) DEFERRABLE, `ux_social_link_network` (network WHERE network<>'otra')
- CHECK: `ck_social_link_network` (valores permitidos), `ck_social_link_url` (HTTPS), `ck_social_link_sort_order` (>0), `ck_social_link_label` (si 'otra' ⇒ label NOT NULL, trim ≤40)

#### `paleta_tema`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| clave | varchar(40) | NO | | Clave slug (a-z0-9, guiones) |
| nombre | varchar(60) | NO | | Nombre (trim, 1-60) |
| color_marca | char(7) | NO | | Hex #RRGGBB |
| color_acento | char(7) | NO | | Hex #RRGGBB |
| es_predefinida | boolean | NO | | Paleta del sistema |
| orden | integer | NO | | Orden (≥0) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_paleta_tema` (id)
- Único: `ix_paleta_tema_clave` (clave)
- CHECK: `ck_paleta_tema_clave` (slug ≤40), `ck_paleta_tema_nombre` (trim, 1-60), `ck_paleta_tema_color_marca` (#RRGGBB), `ck_paleta_tema_color_acento` (#RRGGBB), `ck_paleta_tema_orden` (≥0)
- Trigger: `tg_paleta_tema_no_borrar_predefinida` BEFORE DELETE (función `impedir_borrar_paleta_predefinida`)

#### `tema_configuracion`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | smallint | NO | | PK (singleton = 1) |
| paleta_id | uuid | NO | | FK a paleta_tema |
| color_marca | char(7) | SÍ | | Override color marca |
| color_acento | char(7) | SÍ | | Override color acento |
| logo_clave | varchar(300) | SÍ | | Logo (trim, ≤300) |
| logo_alt | varchar(150) | SÍ | | Alt logo (trim, 3-150) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_tema_configuracion` (id)
- FK: `fk_tema_configuracion_paleta_tema_paleta_id` → `paleta_tema(id)` RESTRICT
- CHECK: `ck_tema_configuracion_singleton` (id=1), `ck_tema_configuracion_color_marca` (#RRGGBB), `ck_tema_configuracion_color_acento` (#RRGGBB), `ck_tema_configuracion_logo_clave` (trim, ≤300), `ck_tema_configuracion_logo_alt` (trim, 3-150), `ck_tema_configuracion_logo_con_alt` (logo_clave y logo_alt ambos NULL o ambos NOT NULL)
- Trigger: `tg_tema_configuracion_no_borrar` BEFORE DELETE (función `impedir_borrar_registro_unico`)

---

### Dominio: Catálogo de productos

#### `producto`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| sku | varchar(8) | NO | 'P-'||lpad(nextval('sku_seq'),6,'0') | SKU único auto-generado |
| nombre | varchar(120) | NO | | Nombre (trim, 1-120) |
| slug | varchar(120) | NO | | Slug único (a-z0-9, guiones) |
| descripcion_corta | varchar(160) | SÍ | | Resumen (trim, ≤160) |
| descripcion | text | SÍ | | Descripción completa (trim, ≤5000) |
| estado | varchar(20) | NO | | 'borrador', 'publicado', 'inactivo' |
| precio | numeric | SÍ | | Precio >0 |
| clave_prod_serv | varchar(8) | SÍ | | Clave SAT producto/servicio |
| objeto_impuesto | varchar(2) | SÍ | | '01','02','03' |
| tasa_iva | numeric | SÍ | | 0, 0.08, 0.16 |
| unidad_medida_id | uuid | SÍ | | FK a unidad_medida |
| vender_en_linea | boolean | NO | | Disponible en tienda |
| published_at | timestamptz | SÍ | | Fecha publicación |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_producto` (id)
- FK: `fk_producto_sat_clave_prod_serv_clave_prod_serv` → `sat_clave_prod_serv(clave)` RESTRICT
- FK: `fk_producto_unidades_medida_unidad_medida_id` → `unidad_medida(id)` RESTRICT
- Únicos: `ix_producto_sku` (sku), `ix_producto_slug` (slug), `ix_producto_codigo_barras` (codigo_barras WHERE NOT NULL), `ux_producto_nombre_activo` (normalizar_nombre(nombre) WHERE estado<>'inactivo')
- CHECK: `ck_producto_nombre` (trim, 1-120), `ck_producto_slug` (slug ≤120), `ck_producto_descripcion_corta` (trim, ≤160), `ck_producto_descripcion` (trim, ≤5000), `ck_producto_estado` (valores permitidos), `ck_producto_precio` (>0), `ck_producto_sku` (patrón P-######), `ck_producto_barcode` (8-14 dígitos), `ck_producto_clave_reservada` (clave_prod_serv ≠ '01010101'), `ck_producto_objeto` (01/02/03), `ck_producto_iva` (0/0.08/0.16), `ck_producto_iva_objeto` (si objeto='01' ⇒ tasa_iva NULL), `ck_producto_publicable` (publicado ⇒ precio, clave_prod_serv, unidad_medida_id, objeto_impuesto NOT NULL)
- Triggers: `tg_producto_sku_inmutable` BEFORE UPDATE (función `impedir_cambiar_sku_producto`), `tg_producto_validar_categorias` AFTER INSERT/UPDATE (función `validar_categorias_producto`)

#### `categoria`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| nombre | varchar(80) | NO | | Nombre (trim, 1-80) |
| slug | varchar(80) | NO | | Slug único (a-z0-9, guiones) |
| activa | boolean | NO | | Activa |
| mostrar_en_menu | boolean | NO | | Visible en menú |
| orden | integer | NO | | Orden (≥0) |
| clave_prod_serv_sugerida | varchar(8) | SÍ | | Clave SAT sugerida |
| objeto_impuesto_sugerido | varchar(2) | SÍ | | Objeto impuesto sugerido |
| tasa_iva_sugerida | numeric | SÍ | | IVA sugerido (0/0.08/0.16) |
| unidad_medida_sugerida_id | uuid | SÍ | | FK unidad medida sugerida |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_categoria` (id)
- FK: `fk_categoria_sat_clave_prod_serv_clave_prod_serv_sugerida` → `sat_clave_prod_serv(clave)` RESTRICT
- FK: `fk_categoria_unidades_medida_unidad_medida_sugerida_id` → `unidad_medida(id)` SET NULL
- Únicos: `ix_categoria_slug` (slug), `ux_categoria_nombre_activa` (normalizar_nombre(nombre) WHERE activa)
- CHECK: `ck_categoria_nombre` (trim, 1-80), `ck_categoria_slug` (slug ≤80), `ck_categoria_orden` (≥0), `ck_categoria_menu_activa` (mostrar_en_menu ⇒ activa), `ck_categoria_objeto` (01/02/03), `ck_categoria_iva` (0/0.08/0.16)
- Trigger: `tg_categoria_validar_productos` AFTER UPDATE (función `tg_validar_categorias_desde_categoria`)

#### `marca`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| nombre | varchar(80) | NO | | Nombre (trim, 1-80) |
| slug | varchar(80) | NO | | Slug único (a-z0-9, guiones) |
| activa | boolean | NO | | Activa |
| orden | integer | NO | | Orden (≥0) |
| logo_clave | varchar(300) | SÍ | | Logo (trim, ≤300) |
| logo_alt | varchar(150) | SÍ | | Alt logo (trim, 5-150) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_marca` (id)
- Únicos: `ix_marca_slug` (slug), `ux_marca_nombre_activa` (normalizar_nombre(nombre) WHERE activa)
- CHECK: `ck_marca_nombre` (trim, 1-80), `ck_marca_slug` (slug ≤80), `ck_marca_orden` (≥0), `ck_marca_logo_clave` (trim, ≤300), `ck_marca_logo_alt` (trim, 5-150), `ck_marca_logo_con_alt` (logo_clave y logo_alt ambos NULL o ambos NOT NULL)
- Trigger: (función `exigir_marca_activa` referenciada en triggers de producto_marca)

#### `unidad_medida`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| clave | varchar(10) | NO | | Clave única (mayúsculas, trim, 1-10) |
| nombre | varchar(50) | NO | | Nombre (trim, 1-50) |
| nombre_plural | varchar(50) | SÍ | | Plural (trim, ≤50) |
| abreviatura | varchar(10) | NO | | Abreviatura (trim, 1-10) |
| clave_unidad_sat | varchar(3) | NO | | Clave SAT unidad |
| acepta_decimales | boolean | NO | | Permite decimales |
| decimales | smallint | NO | | Decimales (0-3) |
| cantidad_minima | numeric | NO | | Mínimo (>0) |
| incremento | numeric | NO | | Incremento (>0) |
| activa | boolean | NO | | Activa |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_unidad_medida` (id)
- FK: `fk_unidad_medida_sat_clave_unidad_clave_unidad_sat` → `sat_clave_unidad(clave)` RESTRICT
- Únicos: `ix_unidad_medida_clave` (clave), `ix_unidad_medida_nombre` (nombre)
- CHECK: `ck_unidad_medida_clave` (upper, trim, 1-10), `ck_unidad_medida_nombre` (trim, 1-50), `ck_unidad_medida_plural` (trim, ≤50), `ck_unidad_medida_abreviatura` (trim, 1-10), `ck_unidad_medida_decimales` (0-3), `ck_unidad_medida_cantidades` (cantidad_minima>0, incremento>0), `ck_unidad_medida_enteros` (si no acepta_decimales ⇒ decimales=0), `ck_unidad_medida_incremento_precision` (si no acepta_decimales ⇒ minima e incremento enteros)

#### `producto_categoria`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| producto_id | uuid | NO | | PK, FK a producto |
| categoria_id | uuid | NO | | PK, FK a categoria |
| es_principal | boolean | NO | | Categoría principal |

**Reglas**
- PK: `pk_producto_categoria` (producto_id, categoria_id)
- FK: `fk_producto_categoria_productos_producto_id` → `producto(id)` CASCADE
- FK: `fk_producto_categoria_categoria_categoria_id` → `categoria(id)` RESTRICT
- Único: `ux_producto_categoria_principal` (producto_id WHERE es_principal)
- Trigger: `tg_producto_categoria_validar` AFTER INSERT/UPDATE/DELETE (función `tg_validar_categorias_desde_relacion`)

#### `producto_marca`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| producto_id | uuid | NO | | PK, FK a producto |
| marca_id | uuid | NO | | PK, FK a marca |
| orden | integer | NO | | Orden (>0) |

**Reglas**
- PK: `pk_producto_marca` (producto_id, marca_id)
- FK: `fk_producto_marca_producto_producto_id` → `producto(id)` CASCADE
- FK: `fk_producto_marca_marca_marca_id` → `marca(id)` RESTRICT
- Único: `uq_producto_marca_producto_id_orden` (producto_id, orden) DEFERRABLE
- CHECK: `ck_producto_marca_orden` (>0)
- Triggers: `tg_producto_marca_activa` BEFORE INSERT/UPDATE (función `exigir_marca_activa`)

#### `producto_imagen`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| producto_id | uuid | NO | | FK a producto |
| orden | integer | NO | | Orden único por producto (>0) |
| imagen_clave | varchar(300) | NO | | Clave/URL (trim, 1-300) |
| texto_alternativo | varchar(150) | NO | | Alt (trim, 5-150) |
| ancho | integer | NO | | Ancho (>0) |
| alto | integer | NO | | Alto (>0) |
| es_principal | boolean | NO | | Imagen principal |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_producto_imagen` (id)
- FK: `fk_producto_imagen_producto_producto_id` → `producto(id)` CASCADE
- Únicos: `uq_producto_imagen_producto_id_orden` (producto_id, orden) DEFERRABLE, `ux_producto_imagen_principal` (producto_id WHERE es_principal)
- CHECK: `ck_producto_imagen_orden` (>0), `ck_producto_imagen_imagen_clave` (trim, 1-300), `ck_producto_imagen_texto_alternativo` (trim, 5-150), `ck_producto_imagen_dimensiones` (ancho>0, alto>0)
- Trigger: `tg_producto_imagen_maximo` BEFORE INSERT/UPDATE (función `limitar_imagenes_producto`)

---

### Dominio: Inventario

#### `existencia`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| producto_id | uuid | NO | | PK, FK a producto |
| almacen_id | uuid | NO | | PK, FK a almacen |
| stock | numeric | NO | 0.0 | Stock total |
| reservado | numeric | NO | 0.0 | Reservado (≤ stock) |
| minimo | numeric | NO | 0.0 | Mínimo (≥0) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_existencia` (producto_id, almacen_id)
- FK: `fk_existencia_productos_producto_id` → `producto(id)` RESTRICT
- FK: `fk_existencia_almacen_almacen_id` → `almacen(id)` RESTRICT
- CHECK: `ck_existencia_stock` (≥0), `ck_existencia_reservado` (≥0), `ck_existencia_minimo` (≥0), `ck_existencia_reservado_stock` (reservado ≤ stock)

#### `movimiento_inventario`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | bigint | NO | | PK (serial) |
| producto_id | uuid | NO | | FK a producto |
| almacen_id | uuid | NO | | FK a almacen |
| sucursal_id | uuid | NO | | FK a sucursal |
| tipo | varchar(20) | NO | | 'entrada','ajuste','reserva','liberacion','venta','entrega' |
| cantidad | numeric | NO | | ≠0; >0 salvo ajuste |
| motivo | varchar(200) | SÍ | | Requerido si tipo='ajuste' |
| pedido_id | uuid | SÍ | | FK a pedido (opcional) |
| usuario | varchar(100) | NO | | Usuario que registra |
| ocurrido_at | timestamptz | NO | now() | Timestamp |

**Reglas**
- PK: `pk_movimiento_inventario` (id)
- FK: `fk_movimiento_inventario_productos_producto_id` → `producto(id)` RESTRICT
- FK: `fk_movimiento_inventario_almacen_almacen_id` → `almacen(id)` RESTRICT
- FK: `fk_movimiento_inventario_sucursales_sucursal_id` → `sucursal(id)` RESTRICT
- CHECK: `ck_movimiento_inventario_tipo` (valores permitidos), `ck_movimiento_inventario_cantidad` (≠0, >0 salvo ajuste), `ck_movimiento_inventario_ajuste_con_motivo` (ajuste ⇒ motivo NOT NULL), `ck_movimiento_inventario_motivo` (trim, ≤200), `ck_movimiento_inventario_usuario` (trim, 1-100)
- Triggers: `tg_movimiento_almacen_sucursal` BEFORE INSERT (función `validar_almacen_movimiento`), `tg_movimiento_solo_agregar` BEFORE DELETE/UPDATE (función `impedir_modificar_movimiento`)

#### `linea_suministro`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| linea_id | uuid | NO | | FK a linea_pedido |
| almacen_id | uuid | NO | | FK a almacen |
| cantidad | numeric | NO | | >0 |

**Reglas**
- PK: `pk_linea_suministro` (id)
- FK: `fk_linea_suministro_linea_pedido_linea_id` → `linea_pedido(id)` CASCADE
- FK: `fk_linea_suministro_almacen_almacen_id` → `almacen(id)` RESTRICT
- Único: `ux_linea_suministro_almacen` (linea_id, almacen_id)
- CHECK: `ck_linea_suministro_cantidad` (>0)

---

### Dominio: Clientes

#### `cliente`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| nombre | varchar(150) | NO | | Nombre (trim, 1-150) |
| rfc | varchar(13) | SÍ | | RFC (formato SAT) |
| regimen_fiscal | varchar(3) | SÍ | | Clave SAT régimen |
| uso_cfdi | varchar(4) | SÍ | | Clave SAT uso CFDI |
| tipo_persona | varchar(20) | SÍ | | 'fisica' o 'moral' |
| regimen_capital_id | uuid | SÍ | | FK regimen capital (solo moral) |
| tipo_venta_id | uuid | NO | | FK a tipo_venta |
| es_generico | boolean | NO | | Cliente genérico (Público en general) |
| datos_por_revisar | boolean | NO | | Bandera revisión |
| calle | varchar(100) | SÍ | | Calle (trim, ≤100) |
| no_exterior | varchar(20) | SÍ | | Número exterior (trim, ≤20) |
| no_interior | varchar(20) | SÍ | | Número interior (trim, ≤20) |
| colonia | varchar(200) | SÍ | | Colonia (trim, ≤200) |
| codigo_postal | char(5) | SÍ | | CP 5 dígitos |
| ciudad | varchar(120) | SÍ | | Ciudad (trim, ≤120) |
| estado | varchar(60) | SÍ | | Estado (trim, ≤60) |
| pais | char(3) | NO | | País ISO-3 (mayúsculas) |
| telefono | char(10) | NO | | Teléfono 10 dígitos |
| razon_social | varchar(254) | SÍ | | Razón social (mayúsculas, trim, 1-254) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_cliente` (id)
- FK: `fk_cliente_regimenes_capital_regimen_capital_id` → `regimen_capital(id)` RESTRICT
- FK: `fk_cliente_sat_regimen_fiscal_regimen_fiscal` → `sat_regimen_fiscal(clave)` RESTRICT
- FK: `fk_cliente_sat_uso_cfdi_uso_cfdi` → `sat_uso_cfdi(clave)` RESTRICT
- FK: `fk_cliente_tipos_venta_tipo_venta_id` → `tipo_venta(id)` RESTRICT
- Únicos: `ux_cliente_telefono` (telefono), `ux_cliente_rfc` (rfc WHERE NOT es_generico)
- CHECK: `ck_cliente_nombre` (trim, 1-150), `ck_cliente_rfc_formato` (patrón RFC), `ck_cliente_rfc_longitud` (12 moral / 13 física), `ck_cliente_tipo_persona` (fisica/moral), `ck_cliente_pais` (A-Z{3}), `ck_cliente_telefono` (10 dígitos), `ck_cliente_calle` (trim, ≤100), `ck_cliente_no_exterior` (trim, ≤20), `ck_cliente_no_interior` (trim, ≤20), `ck_cliente_colonia` (trim, ≤200), `ck_cliente_cp` (5 dígitos), `ck_cliente_ciudad` (trim, ≤120), `ck_cliente_estado` (trim, ≤60), `ck_cliente_razon_social` (upper, trim, 1-254), `ck_cliente_capital_solo_moral` (regimen_capital_id solo si moral), `ck_cliente_fiscal` (si no generico ⇒ todos datos fiscales obligatorios y rfc≠XAXX010101000), `ck_cliente_generico` (si generico ⇒ rfc=XAXX010101000, razon_social=PUBLICO EN GENERAL, regimen_fiscal=616, uso_cfdi=S01, tipo_persona=NULL, regimen_capital_id=NULL)
- Triggers: `tg_cliente_datos_fiscales` BEFORE INSERT/UPDATE (función `validar_datos_fiscales_cliente`), `tg_cliente_telefono` BEFORE INSERT/UPDATE (función `validar_telefono_cliente`)

#### `cliente_contacto`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| cliente_id | uuid | NO | | FK a cliente |
| nombre | varchar(150) | NO | | Nombre (trim, 1-150) |
| correo | varchar(254) | SÍ | | Email válido |
| telefono | char(10) | SÍ | | Teléfono 10 dígitos |
| estado | varchar(20) | NO | | 'aprobado','pendiente','rechazado' |
| es_principal | boolean | NO | | Contacto principal |
| recibe_facturas | boolean | NO | | Recibe facturas por email |
| activo | boolean | NO | | Activo |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_cliente_contacto` (id)
- FK: `fk_cliente_contacto_cliente_cliente_id` → `cliente(id)` CASCADE
- Únicos: `ux_contacto_principal` (cliente_id WHERE es_principal), `ux_contacto_telefono` (telefono WHERE activo AND telefono IS NOT NULL)
- CHECK: `ck_contacto_nombre` (trim, 1-150), `ck_contacto_correo` (formato email ≤254), `ck_contacto_telefono` (10 dígitos), `ck_contacto_estado` (valores permitidos), `ck_contacto_facturas_correo` (recibe_facturas ⇒ correo NOT NULL), `ck_contacto_medio` (telefono OR correo)
- Triggers: `tg_contacto_telefono` BEFORE INSERT/UPDATE (función `validar_telefono_cliente`)

#### `tipo_venta`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| clave | varchar(10) | NO | | Clave única (A-Z0-9 1-10) |
| nombre | varchar(60) | NO | | Nombre (trim, 1-60) |
| es_credito | boolean | NO | | Venta a crédito |
| dias_credito | integer | NO | | Días crédito (≥0, =0 si no crédito) |
| forma_pago_sat | char(2) | SÍ | | Forma pago SAT (2 dígitos) |
| metodo_pago_sat | char(3) | NO | | Método pago SAT (PUE/PPD) |
| activo | boolean | NO | | Activo |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_tipo_venta` (id)
- Único: `ux_tipo_venta_clave` (clave)
- CHECK: `ck_tipo_venta_clave` (A-Z0-9 1-10), `ck_tipo_venta_nombre` (trim, 1-60), `ck_tipo_venta_dias` (dias_credito≥0, =0 si no es_credito), `ck_tipo_venta_forma_pago` (2 dígitos), `ck_tipo_venta_metodo` (es_credito ⇔ metodo_pago_sat='PPD', sino 'PUE')

---

### Dominio: Pedidos y pagos

#### `pedido`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| folio | bigint | NO | nextval('pedido_folio_seq') | Folio secuencial único |
| token | varchar(64) | NO | gen_random_bytes(24) base64url | Token público único |
| cliente_id | uuid | SÍ | | FK a cliente (NULL si invitado) |
| cliente_nombre | varchar(150) | NO | | Nombre (trim, 1-150) |
| cliente_telefono | char(10) | NO | | Teléfono 10 dígitos |
| cliente_correo | varchar(254) | SÍ | | Email (trim, ≤254) |
| sucursal_id | uuid | NO | | FK a sucursal |
| zona_entrega_id | uuid | SÍ | | FK a zona_entrega |
| tipo_entrega | varchar(30) | NO | | 'recoger' o 'domicilio' |
| estado_entrega | varchar(30) | NO | 'nuevo' | 'nuevo','en_preparacion','listo_para_recoger','en_camino','entregado','cancelado' |
| estado_pago | varchar(30) | NO | 'pendiente' | 'pendiente','pagado','vencido','pagado_tras_vencimiento','reembolsado' |
| metodo_pago | varchar(30) | NO | | 'tarjeta','efectivo_mostrador','efectivo_domicilio','spei' |
| subtotal | numeric | NO | | Subtotal ≥0 |
| envio | numeric | NO | | Envío ≥0 |
| total | numeric | NO | | Total = subtotal + envío |
| requiere_factura | boolean | NO | | Requiere factura |
| datos_factura | jsonb | SÍ | | Datos facturación (requerido si requiere_factura) |
| direccion_entrega | jsonb | SÍ | | Dirección entrega (requerido si domicilio) |
| expires_at | timestamptz | SÍ | | Expiración (pendiente) |
| paid_at | timestamptz | SÍ | | Fecha pago (NOT NULL ⇔ pagado) |
| notas | varchar(500) | SÍ | | Notas (trim, ≤500) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_pedido` (id)
- FK: `fk_pedido_cliente_cliente_id` → `cliente(id)` RESTRICT
- FK: `fk_pedido_sucursales_sucursal_id` → `sucursal(id)` RESTRICT
- FK: `fk_pedido_zonas_entrega_zona_entrega_id` → `zona_entrega(id)` RESTRICT
- Únicos: `ux_pedido_folio` (folio), `ux_pedido_token` (token)
- CHECK: `ck_pedido_nombre` (trim, 1-150), `ck_pedido_telefono` (10 dígitos), `ck_pedido_correo` (trim, ≤254), `ck_pedido_tipo_entrega` (recoger/domicilio), `ck_pedido_domicilio` (domicilio ⇒ zona_entrega_id AND direccion_entrega), `ck_pedido_efectivo_domicilio` (efectivo_domicilio ⇒ domicilio), `ck_pedido_estado_entrega` (valores permitidos), `ck_pedido_estado_pago` (valores permitidos), `ck_pedido_metodo_pago` (valores permitidos), `ck_pedido_importes` (subtotal≥0, envio≥0, total=subtotal+envio), `ck_pedido_factura` (requiere_factura ⇒ datos_factura NOT NULL), `ck_pedido_pagado` (pagado ⇔ paid_at NOT NULL), `ck_pedido_notas` (trim, ≤500), `ck_pedido_token` (≥32 chars, alfanumérico + _-)
- Triggers: `tg_pedido_historial` AFTER INSERT/UPDATE (función `registrar_historial_pedido`)

#### `linea_pedido`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| pedido_id | uuid | NO | | FK a pedido |
| producto_id | uuid | NO | | FK a producto |
| sku | varchar(20) | NO | | SKU al momento |
| nombre | varchar(200) | NO | | Nombre al momento (trim, 1-200) |
| cantidad | numeric | NO | | >0 |
| precio_unitario | numeric | NO | | ≥0 |
| subtotal | numeric | NO | | round(precio*cantidad,2) |
| unidad | varchar(10) | NO | | Unidad al momento |
| clave_prod_serv | varchar(8) | SÍ | | Clave SAT al momento |

**Reglas**
- PK: `pk_linea_pedido` (id)
- FK: `fk_linea_pedido_pedidos_pedido_id` → `pedido(id)` CASCADE
- FK: `fk_linea_pedido_productos_producto_id` → `producto(id)` RESTRICT
- Único: `ux_linea_pedido_producto` (pedido_id, producto_id)
- CHECK: `ck_linea_pedido_cantidad` (>0), `ck_linea_pedido_precio` (≥0), `ck_linea_pedido_subtotal` (=round(precio*cantidad,2)), `ck_linea_pedido_nombre` (trim, 1-200)
- Trigger: `tg_linea_pedido_inmutable` BEFORE UPDATE (función `impedir_cambiar_linea_pedido`)

#### `pago`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| pedido_id | uuid | NO | | FK a pedido |
| metodo | varchar(30) | NO | | 'tarjeta','efectivo_mostrador','efectivo_domicilio','spei' |
| proveedor | varchar(30) | NO | | 'mercado_pago','manual' |
| proveedor_pago_id | varchar(100) | SÍ | | ID externo (requerido si mercado_pago) |
| estado | varchar(30) | NO | | 'aprobado','pendiente','rechazado','cancelado' |
| monto | numeric | NO | | >0 |
| referencia | varchar(100) | SÍ | | Referencia (trim, ≤100) |
| raw | jsonb | SÍ | | Respuesta cruda del proveedor |
| usuario | varchar(100) | NO | | Usuario que registra (trim, 1-100) |
| created_at | timestamptz | NO | now() | Auditoría |

**Reglas**
- PK: `pk_pago` (id)
- FK: `fk_pago_pedidos_pedido_id` → `pedido(id)` RESTRICT
- Único: `ux_pago_proveedor_pago_id` (proveedor_pago_id WHERE NOT NULL)
- CHECK: `ck_pago_metodo` (valores permitidos), `ck_pago_proveedor` (mercado_pago/manual), `ck_pago_estado` (valores permitidos), `ck_pago_monto` (>0), `ck_pago_mercado_pago_id` (mercado_pago ⇒ proveedor_pago_id NOT NULL), `ck_pago_referencia` (trim, ≤100), `ck_pago_usuario` (trim, 1-100)

#### `reembolso`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| pago_id | uuid | NO | | FK a pago |
| monto | numeric | NO | | >0 |
| motivo | varchar(200) | NO | | Motivo (trim, 1-200) |
| proveedor_reembolso_id | varchar(100) | SÍ | | ID externo reembolso |
| usuario | varchar(100) | NO | | Usuario (trim, 1-100) |
| created_at | timestamptz | NO | now() | Auditoría |

**Reglas**
- PK: `pk_reembolso` (id)
- FK: `fk_reembolso_pago_pago_id` → `pago(id)` RESTRICT
- Único: `ux_reembolso_proveedor_id` (proveedor_reembolso_id WHERE NOT NULL)
- CHECK: `ck_reembolso_monto` (>0), `ck_reembolso_motivo` (trim, 1-200)

#### `historial_pedido`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | bigint | NO | | PK (serial) |
| pedido_id | uuid | NO | | FK a pedido |
| campo | varchar(20) | NO | | 'estado_pago' o 'estado_entrega' |
| valor_anterior | varchar(30) | SÍ | | Valor previo |
| valor_nuevo | varchar(30) | NO | | Valor nuevo |
| motivo | varchar(200) | SÍ | | Motivo (trim, ≤200) |
| usuario | varchar(100) | NO | | Usuario (trim, 1-100) |
| ocurrido_at | timestamptz | NO | now() | Timestamp |

**Reglas**
- PK: `pk_historial_pedido` (id)
- FK: `fk_historial_pedido_pedidos_pedido_id` → `pedido(id)` CASCADE
- CHECK: `ck_historial_pedido_campo` (estado_pago/estado_entrega)

#### `zona_entrega`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| sucursal_id | uuid | NO | | FK a sucursal |
| nombre | varchar(80) | NO | | Nombre (trim, 1-80) |
| costo | numeric | NO | | Costo ≥0 |
| minimo_compra | numeric | NO | | Mínimo compra ≥0 |
| activa | boolean | NO | | Activa |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_zona_entrega` (id)
- FK: `fk_zona_entrega_sucursal_sucursal_id` → `sucursal(id)` RESTRICT
- Único: `ux_zona_entrega_nombre` (sucursal_id, nombre)
- CHECK: `ck_zona_entrega_nombre` (trim, 1-80), `ck_zona_entrega_costo` (≥0), `ck_zona_entrega_minimo` (≥0)

#### `zona_entrega_cp`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | uuid | NO | | PK |
| zona_id | uuid | NO | | FK a zona_entrega |
| cp | char(5) | NO | | CP 5 dígitos |
| colonia | varchar(200) | SÍ | | Colonia (trim, ≤200) |

**Reglas**
- PK: `pk_zona_entrega_cp` (id)
- FK: `fk_zona_entrega_cp_zona_entrega_zona_id` → `zona_entrega(id)` CASCADE
- Único: `ux_zona_entrega_cp` (zona_id, cp, COALESCE(lower(colonia),''))
- CHECK: `ck_zona_entrega_cp_formato` (5 dígitos), `ck_zona_entrega_cp_colonia` (trim, ≤200)

#### `metodo_pago`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| clave | varchar(30) | NO | | PK: 'tarjeta','efectivo_mostrador','efectivo_domicilio','spei' |
| nombre | varchar(60) | NO | | Nombre (trim, 1-60) |
| orden | integer | NO | | Orden (≥0) |
| vencimiento_minutos | integer | SÍ | | Minutos expiración (NULL si efectivo_domicilio, else 5-10080) |
| activo | boolean | NO | | Activo |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_metodo_pago` (clave)
- CHECK: `ck_metodo_pago_clave` (valores permitidos), `ck_metodo_pago_nombre` (trim, 1-60), `ck_metodo_pago_orden` (≥0), `ck_metodo_pago_vencimiento` (efectivo_domicilio ⇒ NULL, else 5-10080)

#### `store_settings`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | smallint | NO | | PK (singleton = 1) |
| tienda_abierta | boolean | NO | | Tienda abierta |
| mensaje_cerrada | varchar(200) | SÍ | | Mensaje si cerrada (trim, ≤200) |
| limite_pedidos_por_ip | integer | NO | | Límite IP (1-1000) |
| umbral_pocas_existencias | numeric | NO | | Umbral stock bajo (≥0) |
| whatsapp_pedidos | varchar(15) | SÍ | | WhatsApp pedidos (patrón) |
| spei_banco | varchar(60) | SÍ | | Banco SPEI (trim, ≤60) |
| spei_clabe | char(18) | SÍ | | CLABE 18 dígitos |
| spei_titular | varchar(120) | SÍ | | Titular SPEI (trim, ≤120) |
| created_at | timestamptz | NO | | Auditoría |
| updated_at | timestamptz | NO | | Auditoría |
| updated_by | varchar(100) | NO | | Auditoría |

**Reglas**
- PK: `pk_store_settings` (id)
- CHECK: `ck_store_settings_singleton` (id=1), `ck_store_settings_cerrada_con_mensaje` (cerrada ⇒ mensaje NOT NULL), `ck_store_settings_limite_ip` (1-1000), `ck_store_settings_mensaje_cerrada` (trim, ≤200), `ck_store_settings_spei_banco` (trim, ≤60), `ck_store_settings_spei_clabe` (18 dígitos), `ck_store_settings_spei_titular` (trim, ≤120), `ck_store_settings_spei_completo` (banco/titular/clabe todos NULL o todos NOT NULL), `ck_store_settings_umbral` (≥0), `ck_store_settings_whatsapp_pedidos` (patrón)
- Trigger: `tg_store_settings_no_borrar` BEFORE DELETE (función `impedir_borrar_registro_unico`)

---

### Dominio: Catálogos SAT y códigos postales

#### `sat_clave_prod_serv`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| clave | varchar(8) | NO | | PK (8 dígitos) |
| descripcion | varchar(1000) | NO | | Descripción (trim, ≤1000) |
| activa | boolean | NO | true | Activa |

**Reglas**
- PK: `pk_sat_clave_prod_serv` (clave)
- CHECK: `ck_sat_clave_prod_serv_clave` (8 dígitos), `ck_sat_clave_prod_serv_descripcion` (trim, ≤1000)

#### `sat_clave_unidad`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| clave | varchar(3) | NO | | PK (1-3 chars, trim) |
| nombre | varchar(100) | NO | | Nombre (trim, ≤100) |
| simbolo | varchar(20) | SÍ | | Símbolo (trim, ≤20) |
| activa | boolean | NO | true | Activa |

**Reglas**
- PK: `pk_sat_clave_unidad` (clave)
- CHECK: `ck_sat_clave_unidad_clave` (trim, 1-3), `ck_sat_clave_unidad_nombre` (trim, ≤100), `ck_sat_clave_unidad_simbolo` (trim, ≤20)

#### `sat_regimen_fiscal`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| clave | varchar(3) | NO | | PK |
| descripcion | varchar(200) | NO | | Descripción (trim, ≤200) |
| aplica_fisica | boolean | NO | | Aplica persona física |
| aplica_moral | boolean | NO | | Aplica persona moral |

**Reglas**
- PK: `pk_sat_regimen_fiscal` (clave)

#### `sat_uso_cfdi`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| clave | varchar(4) | NO | | PK |
| descripcion | varchar(200) | NO | | Descripción (trim, ≤200) |
| aplica_fisica | boolean | NO | | Aplica persona física |
| aplica_moral | boolean | NO | | Aplica persona moral |

**Reglas**
- PK: `pk_sat_uso_cfdi` (clave)

#### `sat_regimen_fiscal_uso_cfdi`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| regimen_fiscal_clave | varchar(3) | NO | | PK, FK a sat_regimen_fiscal |
| uso_cfdi_clave | varchar(4) | NO | | PK, FK a sat_uso_cfdi |

**Reglas**
- PK: `pk_sat_regimen_fiscal_uso_cfdi` (regimen_fiscal_clave, uso_cfdi_clave)
- FK: `fk_sat_regimen_fiscal_uso_cfdi_sat_regimen_fiscal_regimen_fisc` → `sat_regimen_fiscal(clave)` CASCADE
- FK: `fk_sat_regimen_fiscal_uso_cfdi_sat_uso_cfdi_uso_cfdi_clave` → `sat_uso_cfdi(clave)` CASCADE

#### `codigo_postal`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | bigint | NO | | PK (serial) |
| cp | char(5) | NO | | CP 5 dígitos |
| asentamiento | varchar(200) | NO | | Asentamiento (trim, ≤200) |
| tipo_asentamiento | varchar(60) | NO | | Tipo asentamiento |
| municipio | varchar(120) | NO | | Municipio |
| ciudad | varchar(120) | SÍ | | Ciudad |
| estado | varchar(60) | NO | | Estado |

**Reglas**
- PK: `pk_codigo_postal` (id)
- Único: `ux_codigo_postal_asentamiento` (cp, asentamiento, tipo_asentamiento, municipio)
- CHECK: `ck_codigo_postal_formato` (5 dígitos)

---

### Dominio: Auditoría

#### `audit_log`

| Columna | Tipo | Nulo | Default | Descripción |
|---|---|---|---|---|
| id | bigint | NO | | PK (serial) |
| entidad | varchar(60) | NO | | Nombre tabla (a-z, a-z0-9_) |
| entidad_id | varchar(64) | NO | | ID entidad (trim, 1-64) |
| accion | varchar(20) | NO | | 'alta','cambio','desactivacion','reactivacion','baja' |
| antes | jsonb | SÍ | | Estado anterior |
| despues | jsonb | SÍ | | Estado posterior |
| usuario | varchar(100) | NO | | Usuario (trim, 1-100) |
| ocurrido_at | timestamptz | NO | now() | Timestamp |

**Reglas**
- PK: `pk_audit_log` (id)
- CHECK: `ck_audit_log_entidad` (patrón), `ck_audit_log_entidad_id` (trim, 1-64), `ck_audit_log_accion` (valores permitidos), `ck_audit_log_usuario` (trim, 1-100), `ck_audit_log_estados` (alta: antes NULL & después NOT NULL; baja: antes NOT NULL & después NULL; cambio: ambos NOT NULL)
- Triggers: `tg_audit_log_solo_agregar` BEFORE DELETE/UPDATE (función `impedir_modificar_audit_log`)

---

## Vistas públicas

| Vista | Propósito deducido |
|---|---|
| `v_existencia` | Stock disponible por producto/almacén (stock - reservado) con mínimo y fecha actualización |
| `v_public_aviso_privacidad` | Texto y fecha del aviso de privacidad (desde footer_settings) |
| `v_public_categoria` | Categorías activas para menú público (nombre, slug, orden, mostrar_en_menu, conteo productos) |
| `v_public_codigo_postal` | Códigos postales para autocompletado (cp, asentamiento, tipo, municipio, ciudad, estado) |
| `v_public_disponibilidad` | Disponibilidad por producto/sucursal (agrega existencias de almacenes de la sucursal) |
| `v_public_marca` | Marcas activas para filtro público (nombre, slug, orden, conteo productos) |
| `v_public_metodo_pago` | Métodos de pago activos para checkout (clave, nombre, orden, vencimiento_minutos) |
| `v_public_page` | Página completa (hero, secciones, imágenes, footer, tema, redes) en JSON |
| `v_public_producto` | Productos publicados con búsqueda, imágenes, categorías, marcas, disponibilidad, unidad |
| `v_public_sucursal` | Sucursales activas para localizador (nombre, dirección, CP, horario, mapa, teléfono) |
| `v_public_tema` | Tema activo (colores, logo, paleta) |
| `v_public_tienda` | Configuración tienda (abierta, mensaje, umbral, WhatsApp) |

---

## Funciones

| Función | Propósito deducido |
|---|---|
| `crear_almacen_principal()` | Crea almacén 'A01' al insertar sucursal (trigger `tg_sucursal_crear_a01`) |
| `exigir_marca_activa()` | Valida que la marca esté activa al asociar a producto (trigger `tg_producto_marca_activa`) |
| `fn_aplicar_movimiento(p_producto_id, p_almacen_id, p_tipo, p_cantidad, p_motivo, p_usuario, p_pedido_id)` | Aplica movimiento de inventario y actualiza existencia (entrada/ajuste/reserva/liberacion/venta/entrega) |
| `fn_consultar_pedido_token(p_token)` | Consulta pedido por token público |
| `fn_convertir_reserva_venta(p_pedido_id, p_usuario)` | Convierte reservas en venta (confirma pedido pagado) |
| `fn_crear_pedido(p_json)` | Crea pedido desde JSON (carrito, cliente, entrega, pago) |
| `fn_expirar_pedidos()` | Marca pedidos pendientes vencidos (job programado) |
| `fn_liberar_reserva(p_pedido_id, p_usuario)` | Libera reserva de stock al cancelar/expirar pedido |
| `fn_public_productos(p_q, p_categoria, p_marca, p_sucursal, p_orden, p_limite, p_desplazamiento)` | Búsqueda paginada de productos para catálogo público |
| `fn_registrar_pago_mp(p_provider_payment_id, p_pedido_id, p_monto, p_estado, p_raw)` | Registra pago de Mercado Pago (idempotente por provider_payment_id) |
| `fn_reintentar_pago(p_token)` | Reintenta pago de pedido vencido/pendiente |
| `impedir_borrar_paleta_predefinida()` | Bloquea DELETE de paleta con `es_predefinida=true` |
| `impedir_borrar_registro_unico()` | Bloquea DELETE de tablas singleton (site_settings, footer_settings, store_settings, tema_configuracion) |
| `impedir_cambiar_linea_pedido()` | Bloquea UPDATE en `linea_pedido` (inmutable tras crear) |
| `impedir_cambiar_sku_producto()` | Bloquea cambio de `sku` en `producto` |
| `impedir_modificar_audit_log()` | Bloquea UPDATE/DELETE en `audit_log` |
| `impedir_modificar_movimiento()` | Bloquea UPDATE/DELETE en `movimiento_inventario` |
| `limitar_imagenes_producto()` | Limita cantidad de imágenes por producto (trigger `tg_producto_imagen_maximo`) |
| `limitar_imagenes_seccion()` | Limita cantidad de imágenes por sección (trigger `tg_section_image_maximo`) |
| `normalizar_nombre(texto)` | Normaliza para índices únicos: minúsculas, sin acentos, sin espacios múltiples |
| `proteger_almacen()` | Protege almacén principal de borrado/modificación (trigger `tg_almacen_proteger`) |
| `proteger_rol_sistema()` | Protege roles `es_sistema=true` de borrado/modificación (trigger `tg_rol_sistema`) |
| `registrar_historial_pedido()` | Inserta en `historial_pedido` al cambiar `estado_pago` o `estado_entrega` (trigger `tg_pedido_historial`) |
| `tg_validar_categorias_desde_categoria()` | Valida integridad categorías al actualizar categoría (trigger `tg_categoria_validar_productos`) |
| `tg_validar_categorias_desde_producto()` | Valida que producto tenga al menos una categoría activa (trigger `tg_producto_validar_categorias`) |
| `tg_validar_categorias_desde_relacion()` | Valida integridad al modificar `producto_categoria` (trigger `tg_producto_categoria_validar`) |
| `validar_almacen_movimiento()` | Valida que almacen pertenezca a la sucursal del movimiento (trigger `tg_movimiento_almacen_sucursal`) |
| `validar_categorias_producto(p_producto_id)` | Verifica que producto tenga categoría principal y categorías activas |
| `validar_datos_fiscales_cliente()` | Valida RFC, régimen, uso CFDI, CP fiscal según persona (trigger `tg_cliente_datos_fiscales`) |
| `validar_datos_fiscales_empresa()` | Valida datos fiscales de empresa (trigger `tg_empresa_datos_fiscales`) |
| `validar_sucursal_usuario()` | Valida que usuario pertenezca a sucursal activa (trigger `tg_usuario_sucursal`) |
| `validar_telefono_cliente()` | Valida formato y unicidad de teléfono en cliente/contacto (triggers `tg_cliente_telefono`, `tg_contacto_telefono`) |

---

## Todas las relaciones (llaves foráneas)

Los diagramas de arriba muestran las relaciones principales de cada dominio. Esta tabla lista **todas** las llaves foráneas (49), generada del esquema real; "Al borrar" es la acción ON DELETE.

| Tabla | Columna | Referencia | Al borrar | Restricción |
|---|---|---|---|---|
| `almacen` | `` | `.` | NO ACTION | `fk_almacen_sucursales_sucursal_id` |
| `categoria` | `` | `.` | NO ACTION | `fk_categoria_sat_clave_prod_serv_clave_prod_serv_sugerida` |
| `categoria` | `` | `.` | NO ACTION | `fk_categoria_unidades_medida_unidad_medida_sugerida_id` |
| `cliente` | `` | `.` | NO ACTION | `fk_cliente_regimenes_capital_regimen_capital_id` |
| `cliente` | `` | `.` | NO ACTION | `fk_cliente_sat_regimen_fiscal_regimen_fiscal` |
| `cliente` | `` | `.` | NO ACTION | `fk_cliente_sat_uso_cfdi_uso_cfdi` |
| `cliente` | `` | `.` | NO ACTION | `fk_cliente_tipos_venta_tipo_venta_id` |
| `cliente_contacto` | `` | `.` | NO ACTION | `fk_cliente_contacto_cliente_cliente_id` |
| `empresa` | `` | `.` | NO ACTION | `fk_empresa_regimenes_capital_regimen_capital_id` |
| `empresa` | `` | `.` | NO ACTION | `fk_empresa_sat_regimen_fiscal_regimen_fiscal` |
| `empresa` | `` | `.` | NO ACTION | `fk_empresa_sat_uso_cfdi_uso_cfdi` |
| `existencia` | `` | `.` | NO ACTION | `fk_existencia_productos_producto_id` |
| `existencia` | `` | `.` | NO ACTION | `fk_existencia_almacen_almacen_id` |
| `historial_pedido` | `` | `.` | NO ACTION | `fk_historial_pedido_pedidos_pedido_id` |
| `linea_pedido` | `` | `.` | NO ACTION | `fk_linea_pedido_pedidos_pedido_id` |
| `linea_pedido` | `` | `.` | NO ACTION | `fk_linea_pedido_productos_producto_id` |
| `linea_suministro` | `` | `.` | NO ACTION | `fk_linea_suministro_almacen_almacen_id` |
| `linea_suministro` | `` | `.` | NO ACTION | `fk_linea_suministro_linea_pedido_linea_id` |
| `movimiento_inventario` | `` | `.` | NO ACTION | `fk_movimiento_inventario_almacen_almacen_id` |
| `movimiento_inventario` | `` | `.` | NO ACTION | `fk_movimiento_inventario_productos_producto_id` |
| `movimiento_inventario` | `` | `.` | NO ACTION | `fk_movimiento_inventario_sucursales_sucursal_id` |
| `pago` | `` | `.` | NO ACTION | `fk_pago_pedidos_pedido_id` |
| `pedido` | `` | `.` | NO ACTION | `fk_pedido_sucursales_sucursal_id` |
| `pedido` | `` | `.` | NO ACTION | `fk_pedido_zonas_entrega_zona_entrega_id` |
| `pedido` | `` | `.` | NO ACTION | `fk_pedido_cliente_cliente_id` |
| `producto` | `` | `.` | NO ACTION | `fk_producto_sat_clave_prod_serv_clave_prod_serv` |
| `producto` | `` | `.` | NO ACTION | `fk_producto_unidades_medida_unidad_medida_id` |
| `producto_categoria` | `` | `.` | NO ACTION | `fk_producto_categoria_categoria_categoria_id` |
| `producto_categoria` | `` | `.` | NO ACTION | `fk_producto_categoria_productos_producto_id` |
| `producto_imagen` | `` | `.` | NO ACTION | `fk_producto_imagen_producto_producto_id` |
| `producto_marca` | `` | `.` | NO ACTION | `fk_producto_marca_marca_marca_id` |
| `producto_marca` | `` | `.` | NO ACTION | `fk_producto_marca_producto_producto_id` |
| `reembolso` | `` | `.` | NO ACTION | `fk_reembolso_pago_pago_id` |
| `rol_permiso` | `` | `.` | NO ACTION | `fk_rol_permiso_permiso_permiso` |
| `rol_permiso` | `` | `.` | NO ACTION | `fk_rol_permiso_rol_rol_id` |
| `sat_regimen_fiscal_uso_cfdi` | `` | `.` | NO ACTION | `fk_sat_regimen_fiscal_uso_cfdi_sat_uso_cfdi_uso_cfdi_clave` |
| `sat_regimen_fiscal_uso_cfdi` | `` | `.` | NO ACTION | `fk_sat_regimen_fiscal_uso_cfdi_sat_regimen_fiscal_regimen_fisc` |
| `section_image` | `` | `.` | NO ACTION | `fk_section_image_section_section_id` |
| `sucursal` | `` | `.` | NO ACTION | `fk_sucursal_empresa_empresa_id` |
| `sucursal` | `` | `.` | NO ACTION | `fk_sucursal_usuario_encargado_id` |
| `tema_configuracion` | `` | `.` | NO ACTION | `fk_tema_configuracion_paleta_tema_paleta_id` |
| `unidad_medida` | `` | `.` | NO ACTION | `fk_unidad_medida_sat_clave_unidad_clave_unidad_sat` |
| `usuario` | `` | `.` | NO ACTION | `fk_usuario_rol_rol_id` |
| `usuario` | `` | `.` | NO ACTION | `fk_usuario_sucursal_sucursal_id` |
| `usuario_claim` | `` | `.` | NO ACTION | `fk_usuario_claim_usuario_user_id` |
| `usuario_login` | `` | `.` | NO ACTION | `fk_usuario_login_usuario_user_id` |
| `usuario_token` | `` | `.` | NO ACTION | `fk_usuario_token_usuario_user_id` |
| `zona_entrega` | `` | `.` | NO ACTION | `fk_zona_entrega_sucursal_sucursal_id` |
| `zona_entrega_cp` | `` | `.` | NO ACTION | `fk_zona_entrega_cp_zona_entrega_zona_id` |

## Cómo regenerar este documento

1. **Levantar esquema temporal**  
   En una BD PostgreSQL 11+ vacía, ejecutar todas las migraciones EF Core del proyecto (`dotnet ef database update` o scripts SQL generados) sobre un esquema temporal (p. ej. `doc_tmp_gen`).

2. **Extraer metadatos**  
   Correr las siguientes consultas (ordenadas) y volcar a `esquema.txt` con separador `|`:

   ```sql
   -- Tablas
   SELECT 'TABLA|'||table_name||'|'
   FROM information_schema.tables
   WHERE table_schema='doc_tmp_gen' AND table_type='BASE TABLE'
   ORDER BY table_name;

   -- Columnas
   SELECT 'COLUMNA|'||table_name||'|'||column_name||'|'||data_type||
          CASE WHEN character_maximum_length IS NOT NULL THEN '('||character_maximum_length||')' ELSE '' END||'|'||
          CASE is_nullable WHEN 'NO' THEN 'NOT NULL' ELSE 'null' END||'|'||
          COALESCE(column_default,'')
   FROM information_schema.columns
   WHERE table_schema='doc_tmp_gen'
   ORDER BY table_name, ordinal_position;

   -- Restricciones (PK, FK, UNIQUE, CHECK)
   SELECT 'RESTRICCION|'||tc.table_name||'|'||tc.constraint_name||'|'||
          CASE tc.constraint_type
            WHEN 'PRIMARY KEY' THEN 'p'
            WHEN 'FOREIGN KEY' THEN 'f'
            WHEN 'UNIQUE' THEN 'u'
            WHEN 'CHECK' THEN 'c'
          END||'|'||
          pg_get_constraintdef(c.oid)
   FROM information_schema.table_constraints tc
   JOIN pg_constraint c ON c.conname = tc.constraint_name
   WHERE tc.table_schema='doc_tmp_gen'
   ORDER BY tc.table_name, tc.constraint_type, tc.constraint_name;

   -- Índices (incluye únicos parciales)
   SELECT 'INDICE|'||tablename||'|'||indexname||'|'||indexdef
   FROM pg_indexes
   WHERE schemaname='doc_tmp_gen'
   ORDER BY tablename, indexname;

   -- Triggers
   SELECT 'TRIGGER|'||event_object_table||'|'||trigger_name||'|'||action_timing||' '||event_manipulation
   FROM information_schema.triggers
   WHERE trigger_schema='doc_tmp_gen'
   ORDER BY event_object_table, trigger_name;

   -- Vistas
   SELECT 'VISTA|'||table_name
   FROM information_schema.views
   WHERE table_schema='doc_tmp_gen'
   ORDER BY table_name;

   -- Funciones
   SELECT 'FUNCION|'||p.proname||'('||
          pg_get_function_arguments(p.oid)||')'
   FROM pg_proc p
   JOIN pg_namespace n ON n.oid = p.pronamespace
   WHERE n.nspname='doc_tmp_gen'
   ORDER BY p.proname;
   ```

3. **Generar el Markdown**  
   Ejecutar el script de documentación (parte del repo) que lee `esquema.txt` y produce `docs/diccionario-datos.md` con la estructura definida en esta tarea.

4. **Commit**  
   Añadir `docs/diccionario-datos.md` y `esquema.txt` actualizado al control de versiones.

---

*Fin del documento.*
