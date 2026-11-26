# Revisión de arquitectura — Sitio administrable y tienda

## 1. Inventario técnico

| Componente | Responsabilidad | Tecnología propuesta |
|---|---|---|
| admin-web | Operación y catálogos | Vue 3, TypeScript, Vite, Pinia, Vue Router |
| admin-api | Autorización, escritura y reglas | ASP.NET Core 10, EF Core, Identity |
| public-web | SEO, catálogo, checkout y seguimiento | Nuxt SSR, Cloudflare |
| PostgreSQL | Datos, inventario, pedidos y funciones críticas | Supabase PostgreSQL |
| R2 | Imágenes y respaldos | Cloudflare R2 + CDN |
| Mercado Pago | Pago con tarjeta y webhook | Checkout Pro |

## 2. Evaluación general

La arquitectura propuesta es razonablemente simple para el volumen descrito: un monolito administrativo, un sitio público SSR y una base PostgreSQL compartida. No corresponde agregar microservicios. Los servicios críticos deberían mantenerse dentro de la API administrativa o PostgreSQL según la transacción y seguridad.

### Diagnóstico por área

| Área | Riesgo | Consecuencia | Severidad |
|---|---|---|---|
| Admin local + BD pública | La API local debe soportar disponibilidad limitada | Usuarios no podrán operar si no hay conectividad | Media |
| Supabase gratis | Pausa por inactividad y sin respaldos garantizados | El público puede quedar no disponible; pérdida de datos | Alta |
| R2 y Supabase | Sin dependencias de región o restauración probada | Recuperación lenta o incoherente | Alta |
| Nuxt escribe con funciones SQL | Seguridad de funciones mal configuradas | Acciones no acotadas o escalada | Alta |
| Inventario distribuido por sucursal | Reglas SQL insuficientes o bloqueo incompleto | Sobreventa o reservas inconsistentes | Crítica |
| Webhook de pagos | Firma y consulta inconsistente | Pedido pagado incorrectamente o duplicado | Crítica |
| EF Core + SQL manual | Migraciones pueden salir de sincronía | Contrato público roto o reglas diferentes | Alta |
| Filtro por sucursal | Error en claims o EF query filter | Fuga o modificación de datos ajenos | Crítica |
| Cliente por teléfono/RFC | Índices y flujos concurrentes incompletos | Cuenta o factura incorrecta | Alta |

## 3. Problemas críticos

### 3.1. Inventario y creación de pedidos

La tabla `EXISTENCIA` y `fn_crear_pedido` son el punto de integración más crítico. Deben ejecutarse en una sola transacción que:

1. Bloquee la sucursal o las filas de existencia involucradas.
2. Recalcule precios desde la BD.
3. Valide unidad, mínimo, incremento y disponible.
4. Determine almacenes en el orden definido.
5. Cree el pedido y sus renglones.
6. Inserte el movimiento de reserva.
7. Cree el vencimiento.

No basta `SELECT FOR UPDATE` sobre productos si la entidad real es existencia por almacén. El bloqueo debe cubrir la combinación producto + almacén.

### 3.2. Roles y aislamiento por sucursal

La cookie debe contener el identificador de usuario y sucursal. EF Core debe aplicar el filtro a todas las consultas susceptibles. Sin embargo, un claim es información no privilegiada si no se vuelve a validar contra la BD. Cada operación crítica debe volver a validar la sucursal, permisos y estado del usuario.

El modelo actual describe un rol único antes de D-28 y luego roles administrables. Debe cerrar una matriz de permisos antes de implementar; no debe haber permisos implícitos dentro del frontend.

### 3.3. Seguridad de funciones PostgreSQL

Las funciones públicas deben usar `SECURITY DEFINER` únicamente si el rol público necesita ejecutarlas. Deben fijar `search_path`, validar inputs y no aceptar IDs o totales calculados por el cliente. Se recomienda separarlas por función y no conceder `EXECUTE` general a ningún usuario.

El webhook puede usar una función de registro, pero el rol público no debe registrar pagos arbitrarios; Nuxt debe consultar Mercado Pago y pasar únicamente el resultado validado.

### 3.4. Webhook y idempotencia

El webhook requiere:

- Validación de firma y timestamp si la plataforma lo soporta.
- Consulta obligatoria del pago por ID.
- Validación de pedido y monto.
- Índice único por provider_payment_id.
- Transacción para actualizar pago y pedido.
- Cola o reintento si la actualización falla después de consultar el proveedor.

### 3.5. Arquitectura de datos y migraciones

EF Core debe ser la única fuente del esquema. Los triggers ilustrados pueden implementarse como migraciones SQL controladas, pero no deben convertirse en una segunda fuente de verdad sin pruebas. Las vistas públicas deben estar diseñadas, versionadas y probadas con contratos Nuxt.

Los datos históricos —precio, unidad, nombre SKU, cliente y dirección— deben copiarse al pedido o factura. La normalización no debe hacer que cambiar un catálogo altere documentos anteriores.

## 4. Recomendación tecnológica

Mantener:

- Monolito modular ASP.NET para el admin.
- Nuxt SSR para el público.
- PostgreSQL como única fuente transaccional.
- R2 para objetos.
- Supabase solo como PostgreSQL administrado.

No recomendar:

- Microservicios para inventario, pedidos y clientes.
- CQRS sin una carga o consistencia que lo justifique.
- Event bus o colas distribuidas antes de confirmar que Cloudflare/Supabase necesitan desacoplamiento real.
- Redis para caché, salvo que la caché de 5 minutos no sea suficiente o haya una carga demostrable.

## 5. Operación y despliegue

| Componente | Recomendación |
|---|---|
| Supabase | Pro si la disponibilidad es crítica; implementar cron ligero y monitoreo desde dos proveedores |
| Respaldo | pg_dump diario cifrado fuera de Supabase, prueba mensual de restauración |
| Admin | Azure App Service o hosting administrado equivalente; no exponer el servidor local |
| Nuxt | Cloudflare con variables cifradas y secretos separados por ambiente |
| Mercado Pago | Credenciales de prueba y producción separadas; nunca en repositorio o BD |
| Observabilidad | Logs estructurados, correlación por pedido, métricas y alertas de pagos/inventario |
| Health checks | Nuxt, API, BD, R2 y proveedor de pago |

## 6. Integraciones y fallos

```mermaid
sequenceDiagram
    participant C as Cliente
    participant N as Nuxt
    participant DB as PostgreSQL
    participant MP as Mercado Pago

    C->>N: Confirmar pedido
    N->>DB: Revalidar sucursal, precios e inventario
    DB->>DB: fn_crear_pedido transaccional
    alt Tarjeta
        N->>MP: Crear preferencia
        MP-->>C: Checkout
        MP->>N: Webhook
        N->>MP: Consultar pago
        N->>DB: Registrar pago idempotente
    else Efectivo/SPEI
        N->>C: Instrucciones
    end
```

### Modos de falla

| Dependencia | Si falla | Mitigación |
|---|---|---|
| PostgreSQL | Crear y consultar pedidos no disponible | Caché solo para lectura; no crear pedidos con inventario incierto |
| Mercado Pago API | Preferencia o consulta no disponible | Respuesta segura y reintento controlado |
| Webhook | No llega o llega tarde | Reconciliación periódica por pagos pendientes |
| R2 | Imágenes no cargan | Placeholders y CDN/cache; no detener operación de pedidos |
| PC admin apagada | Operación administrativa sin acceso | Sitio público sigue activo; admin debe desplegarse en hosting antes de operación crítica |
| Cron expiración | Reservas vencidas no se liberan | Job más frecuente y job de reconciliación; alertar |

## 7. Modelo de seguridad propuesto

- HTTPS y HSTS en todas las superficies.
- Identity con bloqueo, MFA recomendado para administradores y cookie segura.
- Roles y permisos autorizados en el backend, no solo en menú.
- Usuario público: solo SELECT sobre vistas públicas y EXECUTE sobre funciones acotadas.
- Usuario admin: escritura sobre tablas permitidas y sin secretos de nube.
- CORS restrictivo para API local, Cloudflare delante del público.
- Turnstile en confirmar pedido y límites por IP/teléfono.
- Retención y minimización de datos personales.
- Auditoría de cambios de pedido, inventario, usuario y catálogo.

## 8. Riesgo del modelo de cliente

El número de teléfono como identidad primaria es conveniente, pero no es confiable por sí solo para verificar la identidad. La documentación usa teléfono y RFC con revisión administrativa. Es correcto mantener una separación entre datos capturados y datos fiscales vigentes.

Un teléfono existente no debe sobrescribir el cliente. Un teléfono nuevo con RFC existente debe crear contacto pendiente. RFC real único debe aplicarse por transacción e índice parcial.

## 9. Plan de implementación recomendado

### Fase 1 — Núcleo seguro

- Deploy PostgreSQL y migraciones.
- Identity y roles mínimos.
- Filtro por sucursal.
- Catálogos empresa/sucursal/almacén.
- Inventario y pedido transaccional.

### Fase 2 — Tienda

- Catálogo público y carrito.
- Checkout y seguimiento.
- Cron de vencimiento.
- Webhook e idempotencia de Mercado Pago.

### Fase 3 — Operación fiscal

- Clientes y contactos.
- Datos fiscales por revisar.
- Decisión sobre PAC, facturación y crédito.

### Fase 4 — Preparación productiva

- Pruebas de carga e inventario concurrente.
- Pruebas de restauración y seguridad.
- Monitoreo y runbook.
- Plan de migrar el admin a hosting si se vuelve indispensable.

## 10. Decisión arquitectónica recomendada

**Adoptar un monolito modular .NET de administración y Nuxt de lectura/escritura acotada, con PostgreSQL como núcleo transaccional.** Esta opción satisface la escala y el equipo propuesto, conserva reglas críticas cerca de la transacción y evita el costo operativo de microservicios.

No implementar facturación CFDI ni crédito durante la misma entrega inicial. Primero demostrar inventario correcto, pago, pedido y operación por sucursal.
