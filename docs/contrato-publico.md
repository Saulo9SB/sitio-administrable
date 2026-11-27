# Contrato público de la base de datos (DOC-004)

Lo único que el sitio público (Nuxt, usuario con `rol_public`) puede leer o ejecutar en PostgreSQL. Ninguna tabla se expone: el sitio lee **vistas** `v_public_*` y llama **funciones** `SECURITY DEFINER` con `search_path` fijo (DB-044). Todo lo demás está revocado.

**Fuente de verdad:** `public-web/server/contrato-bd.json` (columnas y tipos). La prueba `ContratoVistasPublicasTests` (backend) falla si una migración cambia una vista sin actualizar ese archivo, y `test/unit/contrato-bd.spec.ts` (sitio) falla si el sitio consulta una vista o columna que no está en el contrato. Para regenerarlo tras un cambio intencional: `SITIO_ACTUALIZAR_CONTRATO=1 dotnet test --filter ContratoVistasPublicas`.

Reglas para cambiarlo:

1. Agregar columnas o vistas es compatible; renombrar o quitar no: primero se despliega el sitio que deja de usarla y después la migración (ver DEP-002).
2. Toda vista nueva lleva `REVOKE ALL … FROM rol_admin_api` y `GRANT SELECT … TO rol_admin_api, rol_public`.
3. Ninguna vista expone datos personales; los del comprador solo salen por `fn_consultar_pedido_token` con el token del enlace.

## Vistas

### `v_public_page`

Home, secciones y footer publicados (PUB-002)

| Columna | Tipo |
|---|---|
| `page` | jsonb |

### `v_public_tema`

Logo y colores del tema (PUB-037)

| Columna | Tipo |
|---|---|
| `logo_alt` | character varying |
| `logo_clave` | character varying |
| `updated_at` | timestamp with time zone |
| `color_marca` | character |
| `color_acento` | character |
| `paleta_clave` | character varying |

### `v_public_marca`

Marcas activas con productos públicos (PUB-013)

| Columna | Tipo |
|---|---|
| `slug` | character varying |
| `orden` | integer |
| `nombre` | character varying |
| `productos` | bigint |

### `v_public_tienda`

Tienda abierta/cerrada, umbral y WhatsApp (PUB-017)

| Columna | Tipo |
|---|---|
| `tienda_abierta` | boolean |
| `mensaje_cerrada` | character varying |
| `whatsapp_pedidos` | character varying |
| `umbral_pocas_existencias` | numeric |

### `v_public_producto`

Productos publicados y vendibles en línea (PUB-014, PUB-015)

| Columna | Tipo |
|---|---|
| `id` | uuid |
| `sku` | character varying |
| `slug` | character varying |
| `marcas` | jsonb |
| `nombre` | character varying |
| `precio` | numeric |
| `busqueda` | text |
| `imagenes` | jsonb |
| `categorias` | jsonb |
| `disponible` | numeric |
| `updated_at` | timestamp with time zone |
| `descripcion` | text |
| `published_at` | timestamp with time zone |
| `unidad_nombre` | character varying |
| `unidad_decimales` | smallint |
| `descripcion_corta` | character varying |
| `unidad_incremento` | numeric |
| `unidad_abreviatura` | character varying |
| `unidad_nombre_plural` | character varying |
| `unidad_cantidad_minima` | numeric |

### `v_public_sucursal`

Sucursales activas de empresas activas (PUB-013, PUB-016)

| Columna | Tipo |
|---|---|
| `id` | uuid |
| `nombre` | character varying |
| `horario` | character varying |
| `mapa_url` | character varying |
| `telefono` | character varying |
| `direccion` | character varying |
| `abreviatura` | character varying |
| `codigo_postal` | character |

### `v_public_categoria`

Categorías con productos públicos (PUB-013)

| Columna | Tipo |
|---|---|
| `slug` | character varying |
| `orden` | integer |
| `nombre` | character varying |
| `productos` | bigint |
| `mostrar_en_menu` | boolean |

### `v_public_metodo_pago`

Métodos de pago activos y su vencimiento (PUB-029)

| Columna | Tipo |
|---|---|
| `clave` | character varying |
| `orden` | integer |
| `nombre` | character varying |
| `vencimiento_minutos` | integer |

### `v_public_zona_entrega`

Zonas activas por sucursal con costo y mínimo (PUB-026)

| Columna | Tipo |
|---|---|
| `id` | uuid |
| `costo` | numeric |
| `nombre` | character varying |
| `sucursal_id` | uuid |
| `minimo_compra` | numeric |

### `v_public_codigo_postal`

Colonias por CP para la dirección (PUB-034)

| Columna | Tipo |
|---|---|
| `cp` | character |
| `ciudad` | character varying |
| `estado` | character varying |
| `municipio` | character varying |
| `asentamiento` | character varying |
| `tipo_asentamiento` | character varying |

### `v_public_disponibilidad`

Disponible por producto y sucursal, solo almacén principal (PUB-015)

| Columna | Tipo |
|---|---|
| `disponible` | numeric |
| `producto_id` | uuid |
| `sucursal_id` | uuid |

### `v_public_aviso_privacidad`

Texto del aviso de privacidad (PUB-010)

| Columna | Tipo |
|---|---|
| `texto` | text |
| `updated_at` | timestamp with time zone |

### `v_public_uso_cfdi`

Usos de CFDI con tipo de persona (PUB-028)

| Columna | Tipo |
|---|---|
| `clave` | character varying |
| `descripcion` | character varying |
| `aplica_moral` | boolean |
| `aplica_fisica` | boolean |

### `v_public_regimen_fiscal`

Regímenes fiscales con tipo de persona y usos de CFDI (PUB-028)

| Columna | Tipo |
|---|---|
| `usos` | jsonb |
| `clave` | character varying |
| `descripcion` | character varying |
| `aplica_moral` | boolean |
| `aplica_fisica` | boolean |

## Funciones

| Función | Rol | Uso |
|---|---|---|
| `fn_public_productos(p_q text, p_categoria text, p_marca text, p_sucursal uuid, p_orden text, p_limite int, p_desplazamiento int)` | `rol_public` | Búsqueda y listado del catálogo (PUB-014) |
| `fn_crear_pedido(p_json jsonb)` | `rol_public` | Crea el pedido, aparta inventario y devuelve folio, token y total (PUB-030) |
| `fn_consultar_pedido_token(p_token text)` | `rol_public` | Seguimiento del pedido sin datos personales completos (PUB-032) |
| `fn_reintentar_pago(p_token text)` | `rol_public` | Datos para una nueva preferencia de Mercado Pago (PUB-035) |
| `fn_registrar_pago_mp(...)` | solo `rol_admin_api` | Webhook de Mercado Pago (no es del sitio) |
| `fn_expirar_pedidos()` | solo `rol_cron` | Vencimiento de apartados (PUB-036) |

### `fn_public_productos`

Devuelve `TABLE(slug, nombre, descripcion_corta, precio, unidad_abreviatura, unidad_decimales, unidad_cantidad_minima, unidad_incremento, disponible, imagen jsonb, categorias jsonb, marcas jsonb, total bigint)`. `total` es el número de resultados sin paginar. El término se normaliza sin acentos y escapa los comodines de LIKE.

### `fn_crear_pedido(p_json jsonb) → TABLE(folio bigint, token text, total numeric)`

Entrada (la arma `server/utils/orden.ts`; los precios nunca vienen del navegador):

```json
{
  "sucursal": "uuid",
  "entrega": "recoger | domicilio",
  "zona": "uuid | null (obligatoria a domicilio)",
  "metodo": "tarjeta | efectivo_mostrador | efectivo_domicilio | spei",
  "nombre": "≤ 150",
  "telefono": "10 dígitos",
  "correo": "opcional",
  "notas": "opcional",
  "direccion": { "calle": "", "numero": "", "interior": null, "cp": "", "colonia": "", "municipio": "", "estado": "", "referencias": null },
  "factura": false,
  "datosFactura": { "rfc": "", "razonSocial": "", "regimenFiscal": "", "usoCfdi": "", "codigoPostal": "", "correo": "" },
  "lineas": [{ "producto": "uuid", "cantidad": 2 }]
}
```

Cada regla rechaza con `ERRCODE = check_violation` (23514) y un `CONSTRAINT` estable, sin crear filas. `POST /api/orders` los traduce a 409 con `data.code`:

| `CONSTRAINT` | Cuándo | `data.code` en el sitio |
|---|---|---|
| `sucursal_inactiva` | Sucursal inactiva o inexistente | `sucursal_inactiva` |
| `tienda_cerrada` | `store_settings.tienda_abierta = false` | `tienda_cerrada` |
| `metodo_inactivo` | Método de pago inactivo | `metodo_inactivo` |
| `metodo_entrega` | Efectivo a domicilio sin entrega a domicilio | `metodo_inactivo` |
| `cliente_nombre_invalido`, `cliente_telefono_invalido`, `cliente_correo_invalido` | Datos de contacto | `datos_invalidos` |
| `entrega_invalida`, `direccion_invalida` | Forma de entrega o dirección faltante | `datos_invalidos` |
| `lineas_vacias` | Pedido sin líneas | `carrito_vacio` |
| `zona_sucursal` | Zona inactiva o de otra sucursal | `zona_invalida` |
| `producto_no_publicado`, `unidad_inactiva` | Producto ya no vendible | `producto_no_disponible` |
| `cantidad_invalida`, `cantidad_paso_invalido` | Fuera de mínimo, incremento o decimales | `cantidad_invalida` |
| `MINIMO_NO_ALCANZADO` | Subtotal bajo la compra mínima de la zona | `minimo_no_alcanzado` |
| `datos_factura`, `RFC_INVALIDO` | Factura sin datos o RFC inválido/genérico | `datos_invalidos` |
| `LIMITE_TELEFONO` | 5 pedidos con el mismo teléfono en 1 hora | `limite_pedidos` |
| `STOCK_INSUFICIENTE` | No alcanza el disponible de la sucursal | `stock_insuficiente` |

Cualquier otro error es 503 sin detalles (`bd_no_disponible`).

### `fn_consultar_pedido_token(p_token text)`

Solo con un token de 32+ caracteres. Devuelve folio, fecha, nombre del cliente, líneas, subtotal, envío, total, tipo de entrega, método, estados de pago y entrega, vencimiento, fecha de pago e `instrucciones` (sucursal, zona, colonia y CP de la dirección, datos SPEI). No devuelve teléfono, correo ni la dirección completa. Token desconocido → sin filas (el sitio responde 404).

### `fn_reintentar_pago(p_token text)`

`TABLE(pedido_id, folio, total, cliente_nombre, cliente_correo, expires_at, lineas jsonb)` si el pago sigue pendiente y no ha vencido; si no, `check_violation` con `CONSTRAINT = pedido_no_reintentable`.
