# backend

API de administración en ASP.NET Core 10 (EF Core + PostgreSQL). Es la única pieza que escribe contenido, catálogos e inventario desde el admin.

## Proyectos

```mermaid
flowchart RL
    API[Sitio.AdminApi] --> INF[Sitio.Infrastructure] --> APP[Sitio.Application] --> DOM[Sitio.Domain]
```

| Proyecto | Responsabilidad | Puede depender de |
|---|---|---|
| `Sitio.Domain` | Entidades y reglas de negocio puras | Nada (ni EF Core, ni ASP.NET, ni Npgsql) |
| `Sitio.Application` | Casos de uso, DTOs, validaciones | Domain |
| `Sitio.Infrastructure` | EF Core + Npgsql, almacenamiento R2 | Application, Domain |
| `Sitio.AdminApi` | Endpoints HTTP, autenticación | Infrastructure (y transitivamente las demás) |

Las reglas se verifican en `tests/Sitio.Integration.Tests/Architecture/LayerDependencyTests.cs`: si una capa interna referencia a una externa, `dotnet test` falla.

## Configuración común

- `global.json`: SDK 10.0.x (`rollForward: latestFeature`).
- `Directory.Build.props`: `net10.0`, nullable, analizadores `latest-recommended`, **advertencias como errores** y auditoría de vulnerabilidades NuGet.
- `nuget.config`: solo nuget.org, para que el build sea igual en cualquier máquina y en CI.

## Ejecutar la API

```bash
# Una sola vez: cadena de conexión local en user-secrets (fuera del repositorio)
dotnet user-secrets set "ConnectionStrings:Sitio" "Host=localhost;Port=5444;Database=shopping_produccion;Username=shopping_produc;Password=..." --project src/Sitio.AdminApi

dotnet run --project src/Sitio.AdminApi --launch-profile http   # http://localhost:5265
```

Si falta `ConnectionStrings:Sitio`, la API **no arranca** y explica cómo configurarla (no hay `NullReferenceException` en la primera consulta). En servidores se usa la variable de entorno `ConnectionStrings__Sitio`.

## Base de datos y migraciones (DB-001)

- `SitioDbContext` (Infrastructure/Persistence) con Npgsql y **nombres en snake_case** (`EFCore.NamingConventions`): la propiedad `FechaAlta` es la columna `fecha_alta`.
- Las migraciones viven en `src/Sitio.Infrastructure/Persistence/Migrations`. Es código generado, así que los analizadores de estilo no se aplican ahí.
- `dotnet-ef` está fijado en `dotnet-tools.json` con la misma versión que EF Core; `dotnet tool restore` lo instala.

```bash
dotnet tool restore

# Crear una migración (nombre en PascalCase que describa el cambio)
dotnet ef migrations add AgregarSecciones --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi --output-dir Persistence/Migrations

# Aplicarla a la BD configurada en user-secrets
dotnet ef database update --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi

# Ver el SQL (para revisarlo en el PR)
dotnet ef migrations script --idempotent --project src/Sitio.Infrastructure --startup-project src/Sitio.AdminApi
```

Reglas:
- Una migración por tarea. Mientras todo corra en localhost (sin ambientes desplegados), un PR puede llevar varias; desde el primer despliegue, una por PR.
- Nunca editar una migración ya aplicada en un ambiente compartido.
- No desplegar una migración junto con el código que depende de ella (ver CONTRIBUTING).

En cada corrida, `MigrationTests` aplica todas las migraciones en un esquema vacío, las revierte todas (prueba cada `Down`) y las vuelve a aplicar.

### Auditoría (DB-002)

Toda entidad que herede de `AuditableEntity` (Domain/Common) tiene:

| Columna | Tipo | Se llena |
|---|---|---|
| `created_at` | `timestamptz` (UTC) | Al insertar; nunca cambia después, aunque el código lo intente |
| `updated_at` | `timestamptz` (UTC) | Al insertar y en cada modificación |
| `updated_by` | `varchar(100)`, no nulo | Usuario autenticado de la petición; `system` en procesos sin usuario |

- Los valores los asigna `AuditingInterceptor` al guardar. El código de negocio no los toca.
- La configuración de cada entidad auditable llama a `builder.ConfigureAuditColumns()`.
- El usuario sale de `ICurrentUser` (Application). En la API se toma del `HttpContext`; en cualquier otro proceso es `SystemCurrentUser`.
- La hora sale de `TimeProvider`, que las pruebas reemplazan por un reloj fijo.

### Catálogos SAT (DB-008)

| Tabla | Contenido |
|---|---|
| `sat_regimen_fiscal` | c_RegimenFiscal: clave, descripción y si aplica a persona física y/o moral (19 regímenes) |
| `sat_uso_cfdi` | c_UsoCFDI: clave, descripción y física/moral (24 usos) |
| `sat_regimen_fiscal_uso_cfdi` | Compatibilidad régimen ↔ uso (columna "Régimen Fiscal Receptor" del catálogo) |

- **Fuente y versión:** los datos están en `Infrastructure/Persistence/Seeds/CatalogosSatSeed.cs` (constante `Version`).
  - Los regímenes y sus banderas vienen del documento 04 del proyecto.
  - Los usos y la compatibilidad son una transcripción del catálogo CFDI 4.0 del SAT (catCFDI), que no se pudo descargar desde esta red.
  - **Antes de producción, verificarlos contra el `catCFDI_V_40.xls` vigente.** Tampoco están los regímenes 628, 629 y 630, que el documento 04 no incluye.
- **Carga idempotente:** la migración `CatalogosSat` ejecuta `CatalogosSatSeed.UpsertSql()`, que:
  - inserta lo nuevo;
  - actualiza descripciones y banderas;
  - borra compatibilidades que ya no estén en la lista.

  Ejecutarla de nuevo no duplica filas.
- **Cuando el SAT publique cambios:** se editan las listas de `CatalogosSatSeed` y se crea una migración nueva que vuelva a llamar a `UpsertSql()`.
- **Consulta típica** (usos permitidos para un régimen): `RegimenesFiscalesUsosCfdi.Where(x => x.RegimenFiscalClave == "612")`.

### Códigos postales (DB-010)

`codigo_postal` guarda el catálogo nacional de SEPOMEX: un renglón por asentamiento (colonia, fraccionamiento…) con su CP, tipo, municipio, estado y ciudad.

- **Reglas.** El CP tiene 5 dígitos (`ck_codigo_postal_formato`). Un asentamiento no se repite dentro de su CP y municipio (`ux_codigo_postal_asentamiento`); ese índice empieza por `cp`, así que también sirve para la búsqueda por CP (< 50 ms, con prueba). Un CP que no existe devuelve un conjunto vacío.
- **Semilla mínima.** La migración `CodigosPostales` carga unos cuantos CP de prueba (`CodigosPostalesSeed`).
- **Catálogo completo (~145 mil renglones).** Se descarga de Correos de México ("Consulta Códigos Postales" → catálogo completo en TXT) y se carga con:

  ```bash
  dotnet run --project src/Sitio.AdminApi -- importar-sepomex --archivo C:\descargas\CPdescarga.txt
  ```

  `ImportadorSepomex` lee el archivo en Latin-1, toma las columnas por nombre (`d_codigo`, `d_asenta`, `d_tipo_asenta`, `D_mnpio`, `d_estado`, `d_ciudad`) y descarta, contándolos, los renglones con CP inválido o sin colonia. Carga con `COPY` a una tabla temporal y fusiona: inserta lo nuevo y actualiza estado y ciudad. Repetirlo no duplica. No borra colonias que SEPOMEX quite, porque pueden estar en direcciones de clientes.
- **Fecha de actualización.** Anotar en este README la fecha del archivo cargado en cada ambiente. Desarrollo: solo la semilla (2026-11-26).

### Zonas de entrega (DB-027)

| Tabla | Contenido |
|---|---|
| `zona_entrega` | Zona de una sucursal: nombre (único en la sucursal, `ux_zona_entrega_nombre`), costo de envío y compra mínima (ambos ≥ 0; 0 = gratis o sin mínimo), activa. Sin sucursal o con una que no existe → rechazo (NOT NULL y FK) |
| `zona_entrega_cp` | CP que cubre la zona, con colonia opcional (sin colonia = todo el CP). `ux_zona_entrega_cp` evita repetir el CP, o la misma colonia sin importar mayúsculas, dentro de la zona |

### Clientes y tipos de venta (DB-028, doc 05)

| Tabla | Contenido |
|---|---|
| `tipo_venta` | Semilla: **Contado** (`CONT`, PUE, activo, por omisión) y **Crédito 30 días** (`CRED30`, PPD, forma de pago 99, inactivo). Contado → PUE y crédito → PPD (`ck_tipo_venta_metodo`) |
| `cliente` | Teléfono de 10 dígitos único (`ux_cliente_telefono`), nombre, genérico o con factura, tipo de venta, datos fiscales y domicilio fiscal, país (MEX), activo y `datos_por_revisar` (lo creó la web) |
| `cliente_contacto` | Nombre, teléfono y/o correo (`ck_contacto_medio`), recibe facturas (exige correo), principal (uno por cliente, `ux_contacto_principal`) y estado `aprobado`, `pendiente` o `rechazado` |

- **Genérico (público en general).** Lleva `XAXX010101000`, `PUBLICO EN GENERAL`, régimen 616 y uso S01, sin tipo de persona (`ck_cliente_generico`). Varios genéricos pueden compartir ese RFC.
- **Cliente con factura.** Exige tipo de persona, RFC (12 moral, 13 física), razón social en mayúsculas, régimen, uso y CP, y no puede usar el RFC genérico (`ck_cliente_fiscal`, `ck_cliente_rfc_longitud`). Su RFC es único (`ux_cliente_rfc`, índice parcial `WHERE NOT es_generico`).
- **Régimen y uso (`tg_cliente_datos_fiscales`).** Aplican a su tipo de persona y son compatibles entre sí, igual que en la empresa.
- **Un teléfono, un cliente (D-35).** Entre clientes lo cuida `ux_cliente_telefono` y entre contactos activos `ux_contacto_telefono`. Entre ambos, los triggers `tg_cliente_telefono` y `tg_contacto_telefono` lanzan `ux_telefono_cliente`. Un contacto inactivo libera su teléfono. La prueba concurrente queda para QA-019.

### Pedidos (DB-029)

`pedido` guarda cada pedido de la tienda. Lo crea `fn_crear_pedido` (DB-035 a DB-039) en una sola transacción: valida entrada y unidad de venta, toma precios de la BD, calcula envío y total, asigna almacenes en orden determinista, reserva existencias y liga o crea datos fiscales sin modificar clientes existentes. `fn_consultar_pedido_token` expone solo campos de seguimiento. `fn_convertir_reserva_venta`, `fn_liberar_reserva`, `fn_expirar_pedidos` y `fn_registrar_pago_mp` protegen inventario e idempotencia de pagos. El admin lee y cambia estados.

- **Folio.** Sale de la secuencia `pedido_folio_seq` (único, `ux_pedido_folio`). Se muestra como `F-000123` con `Pedido.Formatear`: el PostgreSQL 11 local no tiene columnas generadas.
- **Token de seguimiento.** Es la única llave pública. Por omisión `translate(encode(gen_random_bytes(24), 'base64'), '+/', '-_')`: 32 caracteres aptos para URL. Es único (`ux_pedido_token`) y `ck_pedido_token` exige al menos 32 caracteres de ese alfabeto.
- **Estados independientes (D-21).**
  - `estado_pago`: `pendiente`, `pagado`, `vencido`, `pagado_tras_vencimiento` o `reembolsado`. "aprobado" no existe.
  - `estado_entrega`: `nuevo`, `en_preparacion`, `listo_para_recoger`, `en_camino`, `entregado` o `cancelado`.
  - `paid_at` va lleno solo en los estados pagados (`ck_pedido_pagado`).
- **Entrega y pago.**
  - A domicilio exige zona y dirección (`ck_pedido_domicilio`).
  - Efectivo a domicilio solo con entrega a domicilio (`ck_pedido_efectivo_domicilio`).
  - `total = subtotal + envio`.
- **Copias.** Nombre, teléfono, correo, dirección y datos fiscales (`jsonb`) guardan lo que capturó el cliente. `cliente_id` es opcional: solo si pidió factura (D-34).
- **Índices.** `ix_pedido_vencimiento` (parcial: pendientes con fecha) sirve al vencimiento automático (DB-044).
- **Filtro por sucursal (SEC-009).** Aplica también a los pedidos.

### Contenido, tema y marcas (DB-004, DB-005, DB-006, DB-047, DB-049)

| Tabla | Contenido | Filas |
|---|---|---|
| `site_settings` | Home: título (3–120), objetivo (10–1000), hero y su alt (5–150) | Una sola (id = 1) |
| `section` | Título (≤ 120) y texto (≤ 2000) opcionales, `layout` (`grid` \| `carousel` \| `alternating`, por defecto `grid`), orden, visible (nace oculta) | 0 a N |
| `section_image` | Clave de la imagen, alt (5–150), leyenda (≤ 300), orden, ancho y alto | 0 a N por sección; se borran con su sección |
| `footer_settings` | Logo y alt, frase, teléfono (10 dígitos), correo, dirección, Google Maps (https), WhatsApp (11–15 dígitos) y mensaje, horario, copyright, aviso de privacidad. Todo opcional | Una sola (id = 1) |
| `social_link` | Red (`facebook`, `instagram`, `tiktok`, `youtube`, `linkedin`, `x`, `otra`), etiqueta (solo `otra`), URL https, orden, visible | Una por red, salvo `otra` |
| `paleta_tema` | Clave, nombre, `color_marca` y `color_acento` (`#rrggbb`), predefinida, orden | Base, Ferretería, Florería y Dulcería + las del negocio |
| `tema_configuracion` | Paleta elegida, colores personalizados opcionales, logo del negocio y su alt | Una sola (id = 1), apunta a Base |
| `marca` | Nombre, slug, activa, orden, logo y alt opcionales | Catálogo |

Convenciones que siguen todas (y las tablas que vengan):

- **Las reglas viven también en la BD.** Longitudes, formatos y valores permitidos son restricciones `CHECK` con nombre (`ck_<tabla>_<regla>`), así ningún camino puede guardar un dato inválido. Las expresiones comunes están en `Persistence/SqlChecks.cs`.
- **Lo vacío se guarda como `NULL`.** Un texto opcional no puede ser `''` ni solo espacios; los obligatorios no pueden tener espacios en los extremos. La API recorta y convierte antes de guardar.
- **Imagen y texto alternativo van juntos:** hay los dos o ninguno.
- **Registro único** (`site_settings`, `footer_settings`, `tema_configuracion`): la migración crea la fila, un `CHECK (id = 1)` impide una segunda y un trigger impide borrarla (error `23001`). La API solo las edita.
- **Órdenes únicos diferibles** (`section`, `section_image` por sección, `social_link`): la unicidad se revisa al confirmar la transacción, así un reordenamiento puede intercambiar posiciones fila por fila. EF Core no modela restricciones diferibles; se crean con SQL en la migración.
- **Enums como texto en minúsculas** (`LowercaseEnumConverter`): la BD guarda `grid` o `instagram`, que es lo que valida el `CHECK` y lo que lee el sitio público.
- **Booleanos sin valor por defecto en la BD** cuando el valor inicial es `true` (`social_link.is_visible`, `marca.activa`): con un default, EF Core no distinguiría `false` de "sin asignar".
- **Ids `uuid` v7** generados en .NET (`Guid.CreateVersion7()`), ordenables por fecha de alta.
- **Funciones y triggers** hechos con SQL directo están en `Persistence/SqlFunctions.cs`, cada uno con su `Drop…` para el `Down`.

**Paletas del tema (DB-047).** La BD guarda solo los dos colores; la escala y las variantes con contraste AA las calcula `@sitio/tema` (INF-019/020). `TemaSeed` tiene las mismas paletas que `packages/tema/src/paletas.ts`, y `TemaTests` falla si las dos listas se separan. Las predefinidas tienen el mismo id en todos los ambientes (`md5('paleta_tema:' || clave)`) y un trigger impide borrarlas. Una paleta propia se puede borrar si no está en uso. Volver a correr la semilla actualiza las predefinidas sin tocar la paleta elegida ni los colores personalizados.

**Nombres únicos normalizados (DB-049).** La función `normalizar_nombre(text)` pasa a minúsculas, quita acentos y diéresis (`ñ` → `n`) y colapsa espacios. El índice `ux_marca_nombre_activa` la usa para que "Truper" y "truper" no convivan entre marcas activas; una marca desactivada libera su nombre. El slug es único entre **todas** las marcas, para que una URL nunca cambie de dueño. Se hizo con `translate` en vez de la extensión `unaccent` porque es inmutable de verdad (un índice no se corrompe si cambia el diccionario) y no necesita superusuario. La reutilizarán los productos (DB-020).

**Reglas que valida la API, no la BD:** una sección visible necesita al menos una imagen (RN-11), órdenes consecutivos sin huecos (RN-12), máximo 50 secciones, 30 imágenes por sección y 10 redes (RN-14, RN-22), y que la URL corresponda a la red elegida (RN-21).

### Productos y catálogos (DB-009, DB-011, DB-018 a DB-022, DB-050, DB-051)

| Tabla | Contenido | Reglas en la BD |
|---|---|---|
| `sat_clave_prod_serv`, `sat_clave_unidad` | c_ClaveProdServ y c_ClaveUnidad (semilla mínima; el catálogo completo se importa antes de producción) | Índices trigram (`pg_trgm`) para buscar por descripción o clave |
| `unidad_medida` | Clave (`PZA`), nombre, abreviatura, plural, clave SAT, acepta decimales, decimales (0–3), mínimo e incremento | Sin decimales → decimales 0 y mínimo/incremento enteros. Semilla: pieza, metro, kilo, litro, caja, rollo |
| `categoria` | Nombre, slug, orden, activa, mostrar en menú, datos SAT sugeridos (D-38) | Nombre único normalizado entre activas (`ux_categoria_nombre_activa`); en el menú solo si está activa |
| `producto` | SKU, código de barras, nombre, slug, estado (`borrador` \| `publicado` \| `inactivo`), descripciones, precio con IVA, datos SAT, vender en línea | Ver abajo |
| `producto_imagen` | Clave, alt (5–150), orden, principal, ancho y alto | Máximo 5 (trigger `tg_producto_imagen_maximo`), una principal, orden único diferible. Se borran con el producto |
| `producto_categoria` | Producto, categoría, principal | Ver abajo |
| `producto_marca` | Producto, marca, orden (la primera es la de la tarjeta) | Sin repetir marca; orden único diferible; una marca inactiva no se asigna (`ck_producto_marca_activa`), pero desactivarla no la quita de los productos que ya la tienen. La marca es opcional (D-54) |
| `regimen_capital` | Abreviatura ("S.A. de C.V."), descripción, activo, orden | Abreviatura única sin importar mayúsculas. Semilla: S.A. de C.V., S. de R.L. de C.V., S.A.P.I. de C.V., S.C., A.C. |

**Producto (DB-020, DB-021).**

- **SKU automático.** El SKU sale de la secuencia `sku_seq` (`P-000001`, `P-000002`…) como default de la columna. EF Core lo lee de vuelta al insertar, y un trigger impide cambiarlo (error `23001`). La secuencia no repite aunque dos administradores den de alta al mismo tiempo. El formato `P-` + 6 dígitos alcanza para 999 999 productos.
- **Nombre y código de barras únicos.** El nombre es único normalizado entre productos no inactivos (`ux_producto_nombre_activo`, con `normalizar_nombre`). El código de barras es de 8 a 14 dígitos y único si existe. Su dígito verificador lo valida la API.
- **Regla de publicación.** Un producto publicado siempre tiene precio, clave SAT, unidad y objeto de impuesto (`ck_producto_publicable`). La tasa de IVA puede ser `NULL`, que significa exento. Con objeto de impuesto `01` ("no objeto") no lleva tasa. La clave `01010101` está prohibida.
- **Categorías (DB-050).** Si el producto tiene categorías, exactamente una es la principal: el índice único parcial impide dos y un trigger exige una. Un producto **publicado** necesita su categoría principal **activa** (`ck_producto_publicado_categoria`), así que no se puede quitar la última categoría ni desactivar la principal de un publicado.
  - Estas dos reglas son *constraint triggers* **diferidos**: se revisan al confirmar la transacción, así la API puede publicar y asignar categorías, o cambiar la principal, en cualquier orden.
  - El error lleva el nombre de la regla en `ConstraintName` para que la API responda `409` con un código estable.

**Reglas que quedan para la API:** al publicar, que la unidad esté activa (RN-UM04) y que haya imagen principal (RN-PR01). También el dígito verificador del código de barras y la CLABE, y que el slug se genere del nombre.

### Tienda y auditoría (DB-026, DB-033)

| Tabla | Contenido | Reglas en la BD |
|---|---|---|
| `store_settings` | Tienda abierta y mensaje, datos SPEI (banco, titular, CLABE), WhatsApp de pedidos, umbral de pocas existencias, límite de pedidos por IP | Registro único. Cerrada exige mensaje. SPEI completo o vacío. CLABE de 18 dígitos |
| `metodo_pago` | `tarjeta`, `efectivo_mostrador`, `efectivo_domicilio`, `spei`: nombre, activo, vencimiento en minutos | Fijos (`CHECK` de clave). El efectivo a domicilio nunca vence; los demás vencen entre 5 min y 7 días |
| `audit_log` | Entidad, id, acción (`alta`, `cambio`, `desactivacion`, `reactivacion`, `baja`), antes y después en `jsonb`, usuario, fecha | Solo se agregan renglones: un trigger rechaza `UPDATE`, `DELETE` y `TRUNCATE` incluso al dueño. Índice por entidad, id y fecha descendente |

- **Semilla de la tienda.** La tienda empieza abierta. Los vencimientos son los de RN-T06: tarjeta 30 min, mostrador 24 h, domicilio sin vencimiento y SPEI 24 h. Solo el **efectivo en mostrador** arranca activo; los otros métodos necesitan antes credenciales de Mercado Pago, CLABE o zonas de entrega.
- **Claves en snake_case.** Las claves de varias palabras se guardan así (`efectivo_mostrador`) con `SnakeCaseEnumConverter`.
- **Bitácora.** El interceptor que llena `audit_log` es API-002.

### Roles y privilegios (DB-003, DB-048)

La migración `RolesBd` crea tres **roles de grupo** sin `LOGIN` ni contraseña, solo si no existen, porque los roles son del servidor y no de la base. Su `Down` quita los privilegios pero no borra los roles.

| Objeto | `rol_admin_api` | `rol_public` | `rol_cron` |
|---|---|---|---|
| Tablas de la app (las actuales y las que creen migraciones futuras) | `SELECT`, `INSERT`, `UPDATE`, `DELETE` | — | — |
| Catálogos `sat_*` | `SELECT` | — | — |
| `site_settings`, `footer_settings`, `tema_configuracion`, `store_settings`, `metodo_pago` | Sin `DELETE` | — | — |
| `audit_log` | `SELECT`, `INSERT` | — | — |
| `__EFMigrationsHistory` | — | — | — |
| Secuencias (`sku_seq`…) | `USAGE`, `SELECT` | — | — |
| `v_public_tema` (DB-048), `v_public_page` (DB-007) | `SELECT` | `SELECT` | — |
| `v_public_sucursal`, `v_public_marca`, `v_public_metodo_pago` (PUB-013), `v_public_disponibilidad`, `fn_public_productos` (PUB-014) | `SELECT` / `EXECUTE` | `SELECT` / `EXECUTE` | — |

- **Sin acceso para nadie más.** `PUBLIC` no tiene acceso al esquema. En Supabase también se le quita todo a `anon` y `authenticated`, porque el sitio no expone la BD por la API de Supabase.
- **Quién da los demás permisos.** `rol_public` recibirá las vistas públicas (DB-034) y las funciones de pedido; `rol_cron`, `fn_expirar_pedidos` (DB-044).
- **`v_public_disponibilidad` (PUB-014/PUB-015).** Disponible (`stock - reservado`) de cada producto público por sucursal activa, solo del almacén principal, igual que el total de `v_public_producto`.
- **`fn_public_productos(q, categoria, marca, sucursal, orden, limite, desplazamiento)`.** Búsqueda del catálogo: normaliza el término con `normalizar_nombre` (sin acentos ni mayúsculas) y escapa `%` y `_`. Ordena por `relevancia` (empieza con el término, lo contiene en el nombre, en otro campo), `precio_asc`, `precio_desc` o `nombre`. Cada fila trae `total` con el número de coincidencias. Con 1 000 productos responde en menos de 300 ms (prueba).
- **`v_public_tema`.** Da una fila con la paleta, los colores efectivos (los personalizados, si existen, o los de la paleta), el logo, su alt y `updated_at`. No expone nada más.

**Usuarios con los que se conectan las aplicaciones.** Se crean a mano, una vez por ambiente, con una contraseña que va solo en user-secrets o en el gestor de secretos. Las migraciones las sigue aplicando el dueño del esquema.

```sql
CREATE ROLE sitio_admin_api LOGIN PASSWORD '<desde el gestor de secretos>' IN ROLE rol_admin_api;
CREATE ROLE sitio_public    LOGIN PASSWORD '<desde el gestor de secretos>' IN ROLE rol_public;
```

### Empresa y página pública (DB-012, DB-007)

**`empresa`.** Hoy hay una sola (D-23), pero la tabla tiene id para abrir varias sin migrar.

| Campo | Regla en la BD |
|---|---|
| Abreviatura | Mayúsculas y números, hasta 10, única |
| Razón social | En mayúsculas, sin el régimen capital (CFDI 4.0) |
| Tipo de persona | `fisica` o `moral` |
| RFC | Formato del SAT, único; 12 caracteres si es moral y 13 si es física |
| Régimen capital | Solo para persona moral (`ck_empresa_capital_solo_moral`) |
| Régimen fiscal y uso CFDI | Deben aplicar al tipo de persona y ser compatibles entre sí. Lo revisa el trigger `tg_empresa_datos_fiscales`, que da `ck_empresa_regimen_tipo_persona`, `ck_empresa_uso_tipo_persona` o `ck_empresa_uso_regimen` |
| Otros | Código postal fiscal de 5 dígitos, nombre comercial, logo con alt, activa |

**`v_public_page`.** Es la página pública en un solo documento JSON (contrato del doc 01 §10), legible por `rol_public`.

- **Qué incluye:**
  - el Home;
  - las secciones **visibles**, en orden, con sus imágenes en orden;
  - el footer con las redes **visibles**;
  - `updatedAt`, el cambio más reciente de todo lo anterior.
- **Imágenes.** Van como `key` + dimensiones; Nuxt arma la URL y el `srcset`.
- **Aviso de privacidad.** No va el texto, solo `hasPrivacyNotice`.
- **Caché.** Borrar una sección no mueve `updatedAt`, pero el sitio vuelve a leer la vista al vencer su caché de 5 minutos.

### Sucursales y almacenes (DB-013, DB-014, DB-015)

| Tabla | Contenido | Reglas en la BD |
|---|---|---|
| `sucursal` | Empresa, abreviatura, nombre, dirección, teléfono, horario, mapa (https), código postal, encargado (la FK llega con DB-016), activa | Abreviatura única por empresa; nombre único por empresa, normalizado |
| `almacen` | Sucursal, código, nombre, principal, activo | Código único por sucursal; un solo principal por sucursal y siempre es el `A01` (`ck_almacen_principal_a01`) |

- **A01 automático (DB-014).** El trigger `tg_sucursal_crear_a01` crea el `A01 — Almacén principal` en la misma transacción que la sucursal, sea por EF o por SQL. Si la sucursal se revierte, el A01 también.
- **Protección (DB-015).** El trigger `tg_almacen_proteger` hace cumplir estas reglas:
  - ningún almacén se borra (`ck_almacen_no_borrar`) ni cambia de sucursal;
  - el A01 no cambia de código (*"El almacén principal no puede cambiar de código"*) ni deja de ser principal;
  - el A01 no se desactiva mientras su sucursal esté activa;
  - renombrarlo sí se permite.

### Usuarios, roles y existencias (DB-016, DB-023)

**Usuarios (ASP.NET Identity).** `SitioDbContext` hereda de `IdentityUserContext<Usuario, Guid>`, así que trae usuarios sin las tablas de roles de Identity. Sus tablas son `usuario`, `usuario_claim`, `usuario_login` y `usuario_token`.

- **Un rol por usuario** (`usuario.rol_id`, doc 04 §11.4).
- **Roles y permisos.** `rol` y `permiso`/`rol_permiso`. Los permisos son una lista fija del código (`Domain/Seguridad/Permisos`), la misma que usa el admin-web.
- **Semilla.** Crea el **Administrador** (`es_sistema`) y los roles de fábrica: Encargado, Vendedor y Almacenista, con sus permisos (07 §5).
- **Sucursal (trigger `tg_usuario_sucursal`).** Todo usuario que no sea Administrador tiene sucursal (`ck_usuario_sucursal_obligatoria`), y el Administrador no tiene (`ck_usuario_admin_sin_sucursal`).
- **Rol de sistema (trigger `tg_rol_sistema`).** El rol de sistema es único, no se borra, no se desactiva y no pierde su marca (`ck_rol_sistema`).
- **Encargado.** `sucursal.encargado_id` es FK a `usuario`.
- **Bitácora.** `PasswordHash`, `SecurityStamp` y `ConcurrencyStamp` llevan `[NoAuditar]`: nunca llegan a `audit_log`.

**Movimientos de inventario (DB-024).** `movimiento_inventario` es la historia de cada existencia: sucursal, almacén, producto, tipo, cantidad, motivo, usuario, pedido y fecha. Los tipos son `entrada`, `ajuste`, `reserva`, `liberacion`, `venta` y `entrega`.

- **Cantidades.** Solo un ajuste puede restar, ningún movimiento vale cero y un ajuste lleva motivo.
- **Almacén y sucursal.** El almacén debe ser de la sucursal (`ck_movimiento_almacen_sucursal`).
- **Solo agregar.** Igual que `audit_log`: un trigger rechaza UPDATE, DELETE y TRUNCATE (`23001`), y `rol_admin_api` no tiene esos privilegios (`42501`).

**`fn_aplicar_movimiento` (DB-025).** Es la única puerta para cambiar existencias. En una transacción, bloquea la fila, la crea si no existe, aplica el movimiento e inserta el renglón en `movimiento_inventario`.

| Tipo | Efecto |
|---|---|
| `entrada` | Físico + cantidad |
| `ajuste` | Físico ± cantidad, con motivo |
| `reserva` | Apartado + cantidad, solo si hay disponible |
| `liberacion` | Apartado − cantidad |
| `entrega` | Surte lo apartado: físico y apartado − cantidad |
| `venta` | Salida directa de mostrador desde lo disponible |

- **Errores.** Una salida mayor al disponible (`ck_movimiento_disponible`), liberar de más (`ck_movimiento_reservado`) o más decimales de los que permite la unidad (`ck_movimiento_precision`) no cambian nada.
- **Privilegios.** Solo `rol_admin_api` la ejecuta.

**Existencias (DB-023, D-42).** `existencia` tiene una fila por producto y almacén, con `stock`, `reservado` y `minimo` (`numeric(12,3)`).

- **Reglas en la BD.** Todas las cantidades son ≥ 0, y `reservado` nunca supera a `stock`.
- **Disponible.** Es `stock − reservado`. Está en la vista `v_existencia` y en `Existencia.Disponible`, porque las columnas generadas piden PostgreSQL 12 y el local es 11.

## Almacenamiento de archivos (API-015)

`IAlmacenamiento` (Application) sube (`SubirAsync(stream, clave, contentType)`) y borra (`BorrarAsync(clave)`) archivos. `AddAlmacenamiento(configuration)` elige la implementación con `Almacenamiento:Proveedor`:

| Proveedor | Uso | Configuración |
|---|---|---|
| `local` (por omisión) | Desarrollo y pruebas, mientras no exista R2 (INF-013) | `Almacenamiento:RutaLocal` (por omisión `.almacenamiento`, ignorada por git) |
| `r2` | Producción: Cloudflare R2 con `AWSSDK.S3` | `R2Endpoint`, `R2Bucket`, `R2AccessKeyId`, `R2SecretAccessKey` (en user-secrets o gestor de secretos) |

- **Claves.** `ClavesAlmacenamiento.Nueva("productos")` da `productos/<uuid v7>`: única por versión. Un archivo nunca se sobrescribe; reemplazar es subir con clave nueva y borrar la anterior (API-018). En R2 se sube con `Cache-Control: public, max-age=31536000, immutable`.
- **Claves válidas.** Solo minúsculas, dígitos, `-`, `_`, `.` y `/` entre segmentos, sin `..`. Así el proveedor local no puede escribir fuera de su carpeta.
- **Reintentos.** `AlmacenamientoConReintentos` envuelve siempre al proveedor. Reintenta 3 veces en total, con esperas de 200 ms y 1 s, las fallas de red, 5xx y 429; al final lanza `AlmacenamientoException` (`Transitoria = true`). Las fallas permanentes, como 403 o una clave inválida, no se reintentan.
- **Pendiente con INF-013.** Probar el proveedor `r2` contra el bucket real.
- **Procesar imágenes (API-017).** `ProcesadorImagenes.ProcesarAsync(bytes, "productos")` recibe una imagen ya validada (API-016):
  - aplica la orientación EXIF;
  - genera WebP (calidad 80) de 400, 800 y 1600 px de ancho, sin agrandar nunca;
  - sube las variantes a `<clave>/<ancho>.webp`, que es lo que espera el sitio público, y devuelve solo la clave base.
  - **Sin metadatos.** Recodificar descarta EXIF (GPS), perfiles y comentarios; hay una prueba con un EXIF inyectado.
  - **Si algo falla.** Borra lo que ya había subido.
  - **Librería.** SkiaSharp (MIT), con `SkiaSharp.NativeAssets.Linux.NoDependencies` para CI y servidores Linux; se descartó ImageSharp por su licencia comercial.

## Logs (INF-014)

Serilog escribe **una línea JSON por evento** en la consola, en formato compacto:

| Campo | Contenido |
|---|---|
| `@t` | Fecha UTC |
| `@m` | Mensaje |
| `@l` | Nivel (se omite cuando es Information) |
| `@x` | Excepción |

Cada petición genera un log con:

| Propiedad | Contenido |
|---|---|
| `CorrelationId` | Valor del encabezado `X-Correlation-Id` si es válido (1 a 64 caracteres `A-Z a-z 0-9 . _ -`); si no, se genera uno nuevo. Se devuelve en la respuesta y se agrega a **todos** los logs de esa petición |
| `User` | Usuario autenticado, o `anónimo` |
| `Route` / `RequestPath` | Plantilla de la ruta y ruta real |
| `RequestMethod`, `StatusCode`, `Elapsed` | Método, código de respuesta y duración en ms |

```json
{"@t":"2026-11-24T23:03:05Z","@m":"HTTP \"GET\" \"/health\" → 200 en 5 ms","User":"anónimo","Route":"/health","StatusCode":200,"CorrelationId":"smoke-1"}
```

**Secretos:**
- Nunca se loguean los cuerpos de las peticiones.
- Además, `SensitiveDataEnricher` reemplaza por `***` el valor de cualquier propiedad cuyo nombre contenga password, contraseña, token, secret, authorization, cookie, apikey o clave. Lo hace también dentro de objetos, diccionarios y listas.

Los niveles de log se ajustan en la sección `Serilog` de `appsettings*.json`.

## Formato de errores (API-001)

Los endpoints de administración van bajo `/api/admin` (`app.MapAdminApi()`). Todos los errores se responden como **ProblemDetails** (`application/problem+json`). Siempre incluyen `correlationId`, el mismo valor que aparece en los logs y en el encabezado `X-Correlation-Id`.

| Caso | Código | Cuerpo |
|---|---|---|
| Validación (FluentValidation) | 400 | `errors` por campo, con nombres en camelCase y rutas anidadas: `{"errors":{"nombre":["Es obligatorio."],"direccion.codigoPostal":["Debe tener 5 dígitos."]}}` |
| JSON mal formado | 400 | `title` genérico |
| Regla de negocio (`BusinessRuleException`) | 409 | `code` estable en snake_case y `detail`: `{"code":"producto_sin_precio","detail":"El producto no tiene precio."}` |
| Ruta inexistente | 404 | ProblemDetails |
| Error no controlado | 500 | `title: "Ocurrió un error inesperado."`. **Nunca** incluye el mensaje, el tipo ni el stack trace. El detalle va al log con el mismo `correlationId` |

**Cómo validar un endpoint:** el validador (`AbstractValidator<T>`) va en Application y se registra solo (`AddValidatorsFromAssembly`). En el endpoint se usa `.WithValidation<T>()`:

```csharp
admin.MapPost("/productos", (CrearProducto cmd, ...) => ...).WithValidation<CrearProducto>();
```

Si el cuerpo no es válido, el endpoint no llega a ejecutarse.

## Endpoints de administración (API-002, API-009, API-011, API-012, API-019, API-021, API-026, API-027, API-029, API-030, API-008, API-041 a API-045, API-049, API-060, API-066, API-047, API-048, API-067, API-068, API-070, API-033 a API-035, API-037 a API-040, API-046)

Todos van bajo `/api/admin`.

| Ruta | Métodos | Notas |
|---|---|---|
| `/home` | GET, PUT | Título (3–120) y objetivo (10–1000), recortados |
| `/footer` | GET, PUT | Campos fijos y aviso de privacidad; el logo y las redes van aparte. El teléfono se guarda con 10 dígitos y el WhatsApp con código de país, solo dígitos; acepta espacios, guiones, paréntesis y "+". Lo vacío se guarda como `null` |
| `/tema`, `/tema/paletas` | GET, PUT `/tema` | `{ paletaId }` elige una paleta y descarta lo personalizado; `{ personalizada: { colorMarca, colorAcento } }` guarda dos colores en minúsculas. Paleta inexistente → 404 |
| `/tema/logo` (API-069), `/footer/logo` (API-028) | PUT multipart (`archivo`, `alt`) | Logo PNG, WebP o SVG de máximo 1 MB; el formato se detecta por el contenido. Alt de 3 a 150 en el tema y de 5 a 150 (`ImageLimits`) en el footer. PNG/WebP (≥ 200 px de ancho) se recodifica a **un solo** WebP de máximo 800 px, sin EXIF. El SVG pasa por `SanitizadorSvg` (lista blanca): con `<script>`, `<foreignObject>`, atributos `on*`, `href` que no sea `#id`, `url(...)` externa, `javascript:` o DOCTYPE/entidades se **rechaza**; si es válido se guarda re-serializado (sin comentarios ni metadatos) con `image/svg+xml`. La clave guardada es la ruta completa con extensión (`tema/logo/0193….webp` o `….svg`). Errores → 400 con `errors.archivo` y/o `errors.alt` y `code` del archivo (`archivo_requerido`, `archivo_muy_grande`, `formato_invalido`, `imagen_muy_pequena`, `svg_inseguro`, `svg_invalido`). Responde `{ clave, alt, formato }`; el logo anterior se borra después de guardar el nuevo. El SVG se sirve como imagen (`<img>`), nunca incrustado en el HTML |
| `/store-settings` | GET, PUT | Tienda abierta o cerrada (cerrada exige mensaje), SPEI (CLABE con dígito de control), WhatsApp, umbral, límite por IP y los 4 métodos de pago. Activar SPEI exige sus datos |
| `/marcas` | GET (`?activa=`), GET `/{id}`, POST, PUT `/{id}`, PATCH `/{id}/estado`, PUT `/orden` | El slug se genera del nombre si no llega. Nombre repetido → 409 `marca_duplicada` |
| `/catalogos/regimen-capital` | GET, POST, PUT `/{id}`, PATCH `/{id}/estado` | Abreviatura repetida, sin importar mayúsculas → 409 `regimen_capital_duplicado` |
| `/unidades-medida` | GET, POST, PUT `/{id}`, PATCH `/{id}/estatus` | Reglas de decimales. Desactivar una unidad que usan productos publicados → 409 `unidad_en_uso` |
| `/empresas` | GET, GET `/{id}`, POST, PUT `/{id}` | RFC, abreviatura y razón social en mayúsculas. El endpoint revisa contra los catálogos SAT antes de guardar (400 en `regimenFiscal` o `usoCfdi`). Persona física → sin régimen capital. RFC repetido → 409 `rfc_duplicado` |
| `/empresas/{id}/sucursales`, `/sucursales/{id}` | GET, POST (en empresa activa; si no, 409 `empresa_inactiva`), PUT, GET `/{id}/almacenes` | La respuesta incluye los almacenes, con el A01. El encargado se podrá asignar cuando existan usuarios (DB-016) |
| `/sections` | GET (con número de imágenes y miniatura), GET `/{id}`, POST, PUT `/{id}`, DELETE `/{id}`, PUT `/order` | Se crea al final, hasta 50. Si se pide visible sin imágenes, se guarda oculta con el aviso `seccion_oculta_sin_imagenes` (RN-11). DELETE (API-022) borra la sección y sus imágenes, recompacta el orden a 1..N y después borra los archivos. PUT `/order` `{ ids }` exige todas las secciones exactamente una vez; incompleta, con repetidos o ids ajenos → 400 en `errors.ids` |
| `/footer/social-links` | GET, POST, PUT `/{id}`, DELETE `/{id}`, PUT `/order` | Hasta 10; red repetida → 409 `red_duplicada`. Si la URL es de otra red, se guarda con el aviso `dominio_no_coincide` (RN-21). Al borrar se recompacta el orden |
| `/categories` | GET, GET `/{id}`, POST, PUT `/{id}`, PATCH `/{id}/estado`, PUT `/orden` | Slug generado del nombre. Con productos publicados no se desactiva (409 `categoria_con_productos`); al desactivarla sale del menú |
| `/products` | GET `?q=&categoria=&marca=&estado=&falta=&agotado=&pocas=&pagina=&tamano=` | API-037: `q` busca en el nombre sin acentos (`normalizar_nombre`, índice trigram), el SKU o el código de barras. Filtros combinables: `estado` (`borrador`, `publicado`, `inactivo`), `falta` (un campo de `faltantes`), `agotado` (disponible ≤ 0) y `pocas` (disponible > 0 y ≤ mínimo). Las existencias son las de la sucursal del usuario (SEC-009); el Administrador ve el total. Estado o campo desconocido → 400. Cada renglón trae `disponible` y `faltantes` |
| `/products/{id}` | GET, PUT, DELETE | API-033: detalle con categorías, marcas, imágenes y `faltantes`. El PUT reemplaza todo: `categoriaIds` (al menos una) con `categoriaPrincipalId` y `marcaIds` en orden (0 o más). Categorías o marcas nuevas inexistentes o inactivas, clave SAT fuera del catálogo o unidad inactiva → 400. Al cambiar la principal, sus datos SAT sugeridos llenan **solo** los campos SAT vacíos. Código de barras opcional: EAN-8, UPC-A o EAN-13 con dígito verificador (400 `codigoBarras`) y único (409 `codigo_barras_duplicado`). Un publicado que quedaría incompleto → 409 `producto_incompleto` con `faltantes`. API-035: DELETE solo de borradores (si no, 409 `solo_borrador`); con líneas de pedido → 409 `producto_con_pedidos`. Borra las imágenes en cascada y después sus archivos |
| `/products/{id}/publish`, `/products/{id}/deactivate`, `/products/{id}/activate` | POST | API-034: publica si está completo; si no, 409 `producto_incompleto` con `faltantes` (`precio`, `categoriaPrincipal` —sin principal o inactiva—, `claveProdServ`, `unidadMedida`, `objetoImpuesto`, `imagenPrincipal`; la tasa de IVA vacía es exento). Un inactivo no se publica (409 `producto_inactivo`). API-035: desactivar deja el producto inactivo; activar lo vuelve a publicar si está completo (si no, 409 con `faltantes`); un borrador no se activa (409 `producto_borrador`) |
| `/products/import` | POST `?dryRun=true` multipart (`archivo`) | API-038: CSV (UTF-8, BOM opcional, coma) o XLSX (primera hoja) con la [plantilla de productos](#plantilla-de-productos-api-038-api-046). Responde `{ total, validas, conErrores, filas: [{ fila, valida, errores: [{ columna, mensaje }] }] }` **sin guardar nada**; `fila` es el renglón de la hoja (encabezado = 1). Reglas de la edición (API-033): SKU existente (vacío = alta nueva) y no repetido, código de barras con dígito verificador y único, nombre único, precio > 0, unidad por clave existente y activa, clave SAT del catálogo, categorías y marcas existentes y activas (una inexistente es error de la fila) y, si `estado` es `publicado`, los datos para publicar. 400: sin archivo (`archivo_requerido`), > 5 MB (`archivo_muy_grande`), ilegible o no UTF-8 (`archivo_invalido`), sin las columnas (`encabezados_faltantes` con `faltantes`) |
| `/products/import` | POST sin `dryRun` multipart (`archivo`) | API-039: la misma revisión y después **guarda las filas válidas**: en lotes de 50, una transacción por lote y un savepoint por fila (si la BD rechaza una fila, se deshace solo esa y se reporta). Sin SKU crea el producto; con SKU lo edita con las reglas del PUT (la categoría principal nueva solo llena los datos SAT vacíos). `estado`: `publicado` publica si está completo (un producto nuevo no tiene imagen: queda en borrador con un aviso; se publica tras subir su imagen, p. ej. con el ZIP de API-040), `inactivo` desactiva, `borrador` solo aplica a nuevos; un producto publicado no puede quedar incompleto (la fila se rechaza). Columnas opcionales `existencia_inicial` y `sucursal`: la existencia entra al A01 de la sucursal con un movimiento `entrada` y motivo «importación» (solo productos nuevos; pide además `inventario.ajustar`, si no, se avisa). Responde `{ total, creados, actualizados, publicados, conErrores, filas: [{ fila, resultado: creado\|actualizado\|error, sku, estado, avisos, errores }] }` |
| `/products/images/import` | POST multipart (`archivo` ZIP) | API-040: cada imagen se asigna al producto cuyo SKU (sin importar mayúsculas) o código de barras es el nombre del archivo sin extensión; si no tenía principal queda como principal (alt = nombre, como API-032) y si no, va a la galería mientras haya lugar (máx. 5). Responde `{ asignadas, agregadas, noEncontrados: [archivo], rechazadas: [{ archivo, motivo }] }` (imagen inválida o galería llena). Se ignoran carpetas, `__MACOSX/`, archivos ocultos y `Thumbs.db`. **Seguridad:** el ZIP se lee en memoria, nunca se escribe en disco, y se revisa completo antes de asignar nada; se rechaza todo con 400 si: pesa > 50 MB (`archivo_muy_grande`), no es ZIP (`zip_invalido`), tiene > 200 entradas (`demasiadas_entradas`), alguna ruta es absoluta, usa `..`, `.`, `\`, `:`, segmentos vacíos o caracteres de control (`ruta_insegura`, zip slip), una entrada descomprimida pasa de 5 MB (`imagen_muy_grande`) o el total descomprimido pasa de 200 MB o una entrada se descomprime a más de lo que declara (`zip_sospechoso`, zip bomb). Como Kestrel acepta por omisión ~28.6 MB por petición, **solo este endpoint** sube el límite del cuerpo y del multipart a 51 MB (`RequestSizeLimit` + `WithFormOptions`) |
| `/products/export` | GET `?formato=csv\|xlsx` | API-046: descarga (`Content-Disposition: attachment`, `productos-AAAAMMDD.csv` o `.xlsx`, fecha UTC) con exactamente las columnas de la plantilla y una fila por producto en cualquier estado, ordenados por SKU. El CSV lleva BOM UTF-8 para Excel. Formato desconocido → 400 (`formato`). Pide `productos.ver` (403 sin él) |
| `/payment-methods/{clave}` | PUT | Activar o desactivar y ajustar el vencimiento. Siempre queda al menos uno activo (409 `ultimo_metodo_activo`); SPEI exige sus datos (409 `spei_sin_datos`) |
| `/users` | GET `?q=&pagina=&tamano=`, POST | Lista con rol, sucursal, estado, MFA y último acceso. Crear (API-004): correo único (409 `email_duplicado`). Si no es Administrador, exige una sucursal activa (400 `sucursalId`). Devuelve la **contraseña temporal una sola vez** y el usuario debe cambiarla al entrar |
| `/users/{id}/deactivate`, `/users/{id}/activate` | POST | Nadie se desactiva a sí mismo (409 `no_auto_desactivar`) y siempre queda un Administrador activo (409 `ultimo_admin`). Desactivar cierra sus sesiones |
| `/users/{id}/reset-password` | POST | Nueva contraseña temporal, que se devuelve una vez. Obliga a cambiarla al entrar y cierra sus sesiones. La propia se cambia en `/auth/change-password` |
| `/roles` | GET, POST, PUT `/{id}`, PUT `/{id}/permissions`, DELETE `/{id}` | El Administrador no se edita ni se elimina (409 `rol_protegido`). Los permisos deben existir (400). Cambiar permisos cierra las sesiones de los usuarios del rol. Un rol con usuarios no se elimina (409 `rol_con_usuarios`) |
| `/permisos` | GET | Lista fija de permisos con su descripción |
| `/audit` | GET `?entidad=&id=&desde=&pagina=&tamano=` | Bitácora paginada, más reciente primero. Tamaño máximo 200 |
| `/empresas/{id}/desactivar`, `/empresas/{id}/activar` | POST | Con sucursales activas → 409 `empresa_con_sucursales_activas`, que lista las sucursales en `sucursales` |
| `/sections/{id}/visibility` | POST `{ visible }` | Mostrar una sección sin imágenes → 409 `seccion_sin_imagenes` |
| `/sections/{id}/images/order`, `/section-images/{id}` (API-025) | PUT `/sections/{id}/images/order` `{ ids }`, PUT `/section-images/{id}/file` multipart (`archivo`), DELETE `/section-images/{id}` | Reordenar exige todas las imágenes de esa sección exactamente una vez; incompleta, con repetidos o ids de otra sección → 400 en `errors.ids`. Reemplazar valida como sección (≥ 800 px), conserva alt, leyenda y orden, y borra las variantes anteriores después de guardar. Eliminar recompacta el orden a 1..N y borra los archivos; si era la última imagen de una sección visible, la oculta y responde `{ seccionOculta: true, mensaje, seccion }` (con el aviso `seccion_oculta_sin_imagenes`) |
| `/imagenes/validar` | POST multipart (`archivo`, `uso` = hero, seccion, producto o logo) | Revisa la firma real (JPG, PNG o WebP), que pese ≤ 5 MB y el ancho mínimo (1600 para hero, 800 para sección y producto, 200 para logo). Responde 400 con `formato_invalido`, `archivo_muy_grande` o `imagen_muy_pequena`. Las dimensiones se leen de la cabecera, sin decodificar la imagen |
| `/sucursales/{id}/almacenes` | GET, POST | Almacenes adicionales (A02, A03…); el código va en mayúsculas, es único por sucursal y A01 está reservado |
| `/almacenes/{id}` | PUT (renombrar), POST `/desactivar`, POST `/activar` | El A01 no se desactiva con la sucursal activa (409 `almacen_principal`). Con existencias o apartados → 409 `almacen_con_existencias` |
| `/inventory` | GET `?producto=&almacen=` | Existencias con stock, reservado, disponible, mínimo y si está bajo el mínimo. El filtro de sucursal (SEC-009) muestra solo los almacenes de la sucursal del usuario |
| `/inventory/entries` | POST `{ productoId, almacenId, cantidad, referencia }` | Entrada de mercancía con `fn_aplicar_movimiento` (registra el movimiento). Cantidad ≤ 0 o con más decimales de los que permite la unidad → 400. Almacén de otra sucursal o inactivo → 403 |
| `/inventory/adjustments` | POST `{ productoId, almacenId, cantidad, motivo }` | Ajuste ± con motivo obligatorio (400 sin motivo o con cantidad 0). Si dejaría el físico bajo lo apartado o en negativo → 409 `ajuste_invalido` |
| `/inventory/movements` | GET `?producto=&desde=&hasta=&tipo=&pagina=&tamano=` | Historial paginado, más reciente primero, con sucursal, almacén, cantidad, motivo, usuario y fecha. `desde`/`hasta` son fechas (`hasta` incluye todo el día, en UTC). `desde` posterior a `hasta` o tipo desconocido → 400 |
| `/inventory/{producto}/{almacen}/minimum` | PUT `{ minimo }` | Existencia mínima por almacén (crea la existencia en 0 si no existía). Negativo → 400 |
| `/inventory/alerts` | GET | Productos de la sucursal con mínimo > 0 y disponible ≤ mínimo |
| `/catalogos/sat/regimen-fiscal`, `/catalogos/sat/uso-cfdi` | GET `?tipoPersona=` (y `&regimen=` para el uso) | Listas dependientes para empresa y clientes. Solo piden sesión |
| `/catalogos/sat/prod-serv`, `/catalogos/sat/unidades` | GET `?q=` | API-008: búsqueda por clave (prefijo) o descripción sin acentos (`normalizar_nombre`), máximo 20. `q` de menos de 2 caracteres → 400. Solo piden sesión |
| `/catalogos/cp/{cp}` | GET | API-008: municipio, estado, ciudad y colonias del CP. Formato inválido → 400; CP que no está en el catálogo → 404. Solo pide sesión |
| `/sale-types` | GET, PUT `/{id}` `{ nombre, activo }` | API-066: Contado es el tipo por omisión y no se desactiva (409 `tipo_venta_por_omision`). Activar uno de crédito exige `Ventas:CreditoHabilitado = true` (apagado en v1; si no, 409 `credito_no_habilitado`) |
| `/customers` (alta y edición) | GET `/{id}`, POST, PUT `/{id}` | API-061. Teléfono normalizado a 10 dígitos (quita espacios, guiones y +52). Genérico: RFC, razón social, régimen 616 y uso S01 fijos, con el CP de la empresa. Con factura: tipo de persona, RFC (12 o 13), razón social en mayúsculas, régimen y uso que apliquen y sean compatibles, CP del catálogo y domicilio (calle, número exterior, colonia, ciudad y estado). Errores por campo → 400; RFC o teléfono repetidos → 409 `rfc_duplicado` o `telefono_duplicado`. Tipo de venta inactivo → 400 (salvo que el cliente ya lo tuviera). El alta crea el contacto principal y la edición le actualiza el teléfono |
| `/customers` | GET `?q=&generico=&tipoVenta=&estatus=&pagina=&tamano=` | API-060: busca por teléfono (solo dígitos, desde 3), nombre o razón social sin acentos, o inicio del RFC. `tipoVenta` es la clave (`CONT`); `estatus` es `activo` o `inactivo` (otro → 400) |
| `/delivery-zones` | GET `?sucursal=`, POST, PUT `/{id}` | API-049: `{ sucursalId, nombre, costo, minimoCompra, activa, cps: [{ cp, colonia? }] }`. Un usuario con sucursal solo ve y edita las de la suya: otra sucursal → 403 al crear y 404 al editar. El Administrador indica la sucursal. Cada CP (y colonia) debe existir en `codigo_postal` (400 `cps`). Nombre repetido → 409 `zona_duplicada`. Al editar se reemplazan los CP |

**Cómo está organizado.**

- **Application:** contratos (`record`) y validadores, por módulo (`Contenido`, `Configuracion`, `Catalogos`). Los validadores revisan el valor **normalizado** (`Normalizar.Texto`, `Normalizar.Digitos`, `Normalizar.Color`), el mismo que se guarda.
- **AdminApi:** endpoints delgados en `Modules/*Endpoints.cs`. Usan `SitioDbContext` y los métodos del dominio (`Actualizar`, `Editar`, `CambiarEstado`). Toda respuesta de edición incluye `modificado: { updatedAt, updatedBy }`.

**Errores de la BD → 409 (`DbConstraintErrors`).** Una violación de restricción no es un 500: la BD es la autoridad.

- **Códigos propios.** Las restricciones conocidas tienen su código (`marca_duplicada`, `producto_sin_categoria_activa`…).
- **Códigos genéricos.** Las demás usan el de su tipo: `registro_duplicado`, `referencia_invalida`, `regla_de_datos` u `operacion_no_permitida`.
- **Concurrencia.** Así, si dos peticiones pasan la validación al mismo tiempo, la segunda recibe un 409 claro.

**Bitácora (API-002).** `AuditLogInterceptor` escribe en `audit_log`, dentro del mismo `SaveChanges`, cada alta, cambio, desactivación, reactivación o baja de las entidades marcadas con `[Auditado]`: producto, categoría, marca, unidad, régimen capital, empresa, tema, paletas, Home, footer, tienda y métodos de pago.

- **Qué guarda.** En un cambio guarda solo las columnas que cambiaron; si no cambió nada, no escribe.
- **Qué nunca guarda.** Las columnas de auditoría ni las propiedades marcadas con `[NoAuditar]`, como hashes y secretos.

### Plantilla de productos (API-038, API-039, API-046)

Una sola definición, `PlantillaProductos` (Application), la usan la importación y la exportación, así que el archivo exportado se puede volver a importar. Columnas, en este orden (los encabezados no distinguen mayúsculas ni el orden al importar; las columnas extra se ignoran):

| Columna | Contenido |
|---|---|
| `sku` | SKU de un producto existente; vacío = producto nuevo (el SKU lo asigna el sistema) |
| `codigo_barras` | EAN-8, UPC-A o EAN-13 con dígito verificador; opcional |
| `nombre` | Obligatorio |
| `descripcion_corta`, `descripcion` | Texto opcional |
| `precio` | Decimal con punto (`199.90`), mayor que 0 |
| `unidad` | Clave de la unidad de medida (`PZA`) |
| `clave_prod_serv` | Clave SAT de 8 dígitos del catálogo |
| `objeto_impuesto` | `01` a `04` (`2` se lee como `02`) |
| `tasa_iva` | Decimal (`0.16`); vacío = exento |
| `categorias` | Nombres (o slugs) separados por `\|`; la primera es la principal |
| `marcas` | Nombres (o slugs) separados por `\|`, en orden |
| `vender_en_linea` | `si`/`no` (acepta `sí`, `true`/`false`, `1`/`0`, `verdadero`/`falso`) |
| `estado` | `borrador` (si va vacío), `publicado` o `inactivo` |

Columnas **opcionales** (API-039; no se exportan ni se exigen):

| Columna | Contenido |
|---|---|
| `existencia_inicial` | Existencia con la que entra un producto **nuevo** (SKU vacío) al A01; respeta los decimales de su unidad. Para uno existente se usa una entrada de inventario |
| `sucursal` | Abreviatura de la sucursal activa donde entra la existencia; vacía si solo hay una |

**Fórmulas (CSV injection).** Al exportar, un texto que empieza con `=`, `+`, `-`, `@`, tabulador o retorno se prefija con `'` para que Excel no lo ejecute; al importar, ese apóstrofo se quita. En XLSX las celdas se escriben como texto en línea y los números como números.

## Sesión (SEC-001, SEC-002)

Todo `/api/admin` exige sesión, salvo `POST /auth/login`. Los permisos por acción (403) llegan con SEC-007.

**Cookie de sesión (`sitio.sesion`).** Es de ASP.NET Identity (`AddIdentityCore<Usuario>` + `AddIdentityCookies`) y es:

- `HttpOnly`;
- `Secure` siempre (`CookieSecurePolicy.Always`);
- `SameSite=Strict`;
- con expiración **deslizante** de 30 minutos (`Auth:SesionMinutos`).

**Respuestas sin sesión o sin permiso.** Es una API para una SPA: sin sesión responde **401** y sin permiso **403**, nunca una redirección.

**Endpoints.**

| Ruta | Qué hace |
|---|---|
| `POST /auth/login` `{ correo, contrasena }` | 200 con la sesión y la cookie |
| `POST /auth/logout` | 204 |
| `GET /auth/me` | Nombre, correo, rol, si es Administrador, sucursal y permisos |

**Protección contra fuerza bruta.**

- Correo inexistente, contraseña incorrecta, usuario inactivo o bloqueado dan el **mismo 401 con el mismo mensaje**: no se revela si el correo existe.
- **5 fallos seguidos bloquean la cuenta 15 minutos.**
- Más de **10 intentos de login por minuto desde una IP** → **429** (`Auth:LoginPorMinuto`).

**Claims de la sesión.** `rol`, `es_administrador`, `sucursal_id` y un `permiso` por cada permiso; el Administrador tiene todos. `updated_by` y `audit_log.usuario` quedan con el correo del usuario.

**Pruebas.** `AdminApiDbTestBase` crea un Administrador de pruebas con `UserManager` e inicia sesión por HTTPS, porque la cookie es `Secure`.

### Contraseñas, primer Administrador, permisos, CSRF y MFA (SEC-003, SEC-004, SEC-005, SEC-007, SEC-012)

**Contraseñas (SEC-003).** Al menos 10 caracteres, con letras y números; los mensajes de Identity están en español.

- Un usuario con `debe_cambiar_contrasena` (contraseña temporal) solo puede llamar a `POST /auth/change-password` `{ actual, nueva }`, `/auth/me`, `/auth/csrf` y `/auth/logout`.
- Cualquier otra ruta responde **403** con `code: password_change_required`.

**Primer Administrador (SEC-004).**

```bash
# La contraseña temporal se toma de la variable SITIO_ADMIN_PASSWORD (si existe) o se pide sin mostrarse.
dotnet run --project src/Sitio.AdminApi -- seed-admin --email duena@negocio.mx --name "Ana López"
```

- **Contraseña.** Sin la variable, se pide en la consola sin mostrarse. Nunca va como argumento, porque quedaría en el historial.
- **Resultado.** Crea el usuario con el rol de sistema y la contraseña marcada como temporal. Si ya hay un Administrador, no cambia nada.
- **Sin `--email` o `--name`.** Muestra el uso y sale con código 2.

**Permisos (SEC-007).** `Security/PermisosPorRuta` asigna a cada ruta de `/api/admin` el permiso de lectura (GET) o de escritura (POST, PUT, PATCH, DELETE).

- La convención `ConPermisosPorRuta()` agrega a cada endpoint la política `permiso:<clave>`, que exige el claim `permiso`.
- Sin el permiso → **403**.
- `Every_admin_endpoint_has_a_permission_or_is_session_only` falla si un endpoint nuevo queda sin regla.
- La matriz está documentada en [docs/matriz-permisos.md](../docs/matriz-permisos.md) (DOC-003), y una prueba la compara con la semilla.

**CSRF (SEC-012).** El login, `/auth/me` y `/auth/csrf` dejan la cookie legible `XSRF-TOKEN`, ligada a la sesión.

- Toda escritura bajo `/api/admin` (salvo el login) debe traer ese valor en el encabezado `X-XSRF-TOKEN`; sin él → **400** `csrf_invalido`.
- El admin-web ya lo hace (`src/api/http.ts`).

**Revalidación por petición (SEC-008, SEC-010).** En cada petición, `ValidadorSesion` revisa la sesión contra la BD (`SecurityStampValidator` con `ValidationInterval = 0`).

- **Qué invalida la sesión.** Si el usuario se desactivó o su *security stamp* cambió, la sesión se cierra (**401**). El stamp cambia al cambiar contraseña, MFA o los permisos de su rol.
- **Claims siempre frescos.** Si la sesión sigue válida, los claims (rol, sucursal, permisos) se regeneran desde la BD. Así, un cambio de rol o de sucursal aplica en la siguiente petición y un claim manipulado no concede nada.
- **Al cambiar los permisos de un rol,** se renueva el stamp de todos sus usuarios.
- ⚠️ `ConfigureApplicationCookie` asigna solo `OnRedirectToLogin` y `OnRedirectToAccessDenied`. Reemplazar `Events` completo desconectaba este validador.

**Filtro por sucursal (SEC-009).** `SitioDbContext` aplica filtros globales con la sucursal del usuario (`IFiltroSucursal`). En la API sale de los claims (`FiltroSucursalHttp`), que se revalidan contra la BD en cada petición.

- **Qué filtra.** Un usuario que no es Administrador solo ve su `sucursal`, sus `almacen`, sus `movimiento_inventario` y las `existencia` de sus almacenes, aunque el endpoint olvide filtrar.
- **Sin filtro.** El Administrador y los procesos de sistema (migraciones y pruebas).
- **Saltarse el filtro.** `IgnoreQueryFilters()` solo se permite con el comentario `SEC-009: revisado` en la misma línea o en la anterior; `IgnoreQueryFiltersTests` lo verifica.

**MFA opcional; obligatorio solo si se configura (SEC-006, D-56).** Por defecto `Auth:MfaObligatorioAdministrador=false`: nadie necesita MFA para trabajar y cada usuario la activa desde *Seguridad de mi cuenta*. Si se pone en `true`, el Administrador sin MFA solo puede enrolarse, cambiar la contraseña, consultar su sesión y salir; lo demás responde **403** `mfa_obligatorio`.

**MFA con TOTP (SEC-005).**

| Paso | Qué hace |
|---|---|
| `POST /auth/mfa/enrolar` | Devuelve la clave y la URI `otpauth://` para el QR |
| `POST /auth/mfa/verificar` `{ codigo }` | Con un código válido activa MFA y devuelve 10 códigos de recuperación. Con uno incorrecto → 400, y MFA no se activa |
| Login con MFA activo | Pide `codigo` (o `codigoRecuperacion`); sin él → 401 `mfa_requerido` |

Volverlo obligatorio para el Administrador es SEC-006 (apagado por defecto, D-56).

## Health check (INF-015)

`GET /health`, sin autenticación:

| Estado | Código | Cuerpo |
|---|---|---|
| Todo responde | 200 | `{"status":"Healthy","components":{"database":{"status":"Healthy",...}}}` |
| La BD no responde | 503 | `{"status":"Unhealthy","components":{"database":{"status":"Unhealthy",...}}}` |

- Cada componente tiene un límite de 3 s, así que con la BD caída responde 503 en menos de 5 s.
- No expone mensajes de error ni la cadena de conexión.
- El chequeo de **R2** se agrega en API-015, cuando exista el bucket (INF-013).

## Seguridad HTTP (SEC-011)

- **CORS:** solo se aceptan los orígenes de `Cors:AllowedOrigins`. En desarrollo es `http://localhost:5173`, el admin-web. Un origen no listado no recibe `Access-Control-Allow-Origin`, ni siquiera en el preflight. En producción se configura con `Cors__AllowedOrigins__0=https://admin.<dominio>`.
- **Encabezados en todas las respuestas:**
  - `X-Content-Type-Options: nosniff`
  - `X-Frame-Options: DENY`
  - `Referrer-Policy: no-referrer`
  - `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`
  - `Cross-Origin-Resource-Policy: same-site`
- **HSTS:** `max-age` de 1 año, con subdominios, en todos los entornos salvo Development. ASP.NET no lo envía a `localhost`; por eso las pruebas usan el host `admin-api.test`.

## Pruebas

- **Contrato con el sitio público (QA-009).** `ContratoVistasPublicasTests` compara las columnas y tipos de cada `v_public_*` y la firma de cada `fn_public_*` con `public-web/server/contrato-bd.json`. Si una migración renombra o cambia una columna, CI falla. Tras un cambio intencional, regenera el archivo con `SITIO_ACTUALIZAR_CONTRATO=1 dotnet test --filter ContratoVistasPublicas` y ajusta el sitio.

| Proyecto | Tipo | Requiere BD |
|---|---|---|
| `Sitio.Domain.Tests` | Unitarias del dominio | No |
| `Sitio.Application.Tests` | Unitarias de casos de uso | No |
| `Sitio.Integration.Tests` | Arquitectura (`Architecture`), API en memoria con `WebApplicationFactory` (`Api`) e integración con PostgreSQL (`Integration`) | Solo `Integration` |

```bash
dotnet test --filter "Category!=Integration"   # rápido, sin base de datos
dotnet test --filter "Category=Integration"    # usa la variable SITIO_TEST_DB
dotnet test                                    # todo
```

Las pruebas de BD usan `PostgreSqlFixture`: lee la cadena de `SITIO_TEST_DB`, crea un esquema `test_xxxxxxxx` por corrida (con `search_path` apuntando a él) y lo borra al terminar. Si la variable no existe, las pruebas fallan con un mensaje que lo explica.

`LocalDatabaseTests` también verifica que la base **no** esté en modo Oracle de EDB (tipo `DATE` estándar, `NULL || 'x'` = `NULL`) y que existan las extensiones requeridas.

Las pruebas HTTP con BD (`Api/*ApiTests`, colección `PostgreSQL API`) usan **otro** esquema temporal, porque los endpoints confirman sus cambios. Por eso cada prueba usa nombres únicos o fija los campos que revisa.

**Datos de prueba (QA-001).** `Database/DatosPrueba.Base` es SQL para la transacción de cada prueba: 1 empresa, 2 sucursales, 3 almacenes, 5 productos (3 por pieza y 2 por kilo) y un usuario por rol, todos con ids deterministas (`DatosPrueba.Id("…")`).

`SeguridadBdTests` comprueba los privilegios asumiendo cada rol (`GRANT rol_x TO CURRENT_USER; SET LOCAL ROLE rol_x`) dentro de la transacción que se revierte. Por eso el usuario de `SITIO_TEST_DB` necesita `CREATEROLE`; en local lo da `db/setup-local.sql`, y en el CI se usa `postgres`.

> Aserciones: se usa `Assert` de xUnit. No se usa FluentAssertions porque desde la v8 requiere licencia comercial.

## Integración continua

Workflow: [`.github/workflows/backend.yml`](../.github/workflows/backend.yml) (INF-008).

| Cuándo | Qué hace |
|---|---|
| Cada PR que toca `backend/`, `db/` o el propio workflow; push a `main`; manual | `restore` → `build -c Release` (advertencias como errores, auditoría NuGet) → `dotnet test` con todas las categorías |

- Las pruebas de integración corren contra un servicio **`postgres:17`** (la versión de Supabase), no contra el EDB 11 local (D-50). Así se detectan diferencias de versión aunque en local pasen.
- Antes de las pruebas aplica [`db/extensions.sql`](../db/extensions.sql), la misma lista de extensiones que usa `db/setup-local.sql`.
- Los resultados `.trx` se publican como artefacto `test-results` aunque el job falle.
- **Bloqueo del merge:** se activa en GitHub, en *Settings → Branches → main*: "Require status checks to pass" con el check `build y pruebas`. Requiere que el repositorio ya esté en GitHub (pendiente de INF-001).
