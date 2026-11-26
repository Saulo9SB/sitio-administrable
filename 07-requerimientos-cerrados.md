# 07 — Recomendaciones cerradas y correcciones de requerimientos

> **Estado:** versión corregida para implementación
>
> Este documento consolida las decisiones recomendadas por el análisis funcional, UI/UX, arquitectura y base de datos. Cuando entre en conflicto con los documentos 01–06, prevalece este documento hasta que exista una decisión nueva registrada en `02-decisiones.md`.

## 1. Alcance mínimo confirmado

### Implementar en la versión 1

- Sitio público administrable.
- Tienda sin cuentas de cliente.
- Sucursal obligatoria antes de agregar productos si existen varias sucursales.
- Catálogo, carrito y checkout.
- Mercados Pago para tarjeta.
- Efectivo en mostrador y domiciliario.
- Transferencia SPEI con confirmación manual.
- Inventario por sucursal y almacén.
- Pedidos con estados separados de pago y entrega.
- Administración de usuarios, roles, sucursal, productos, clientes y pedidos.
- Auditoría de cambios críticos.
- Datos fiscales para solicitud manual de factura; **no incluir timbrado CFDI automático** en esta entrega.

### No implementar en esta entrega

- Crédito comercial y complementos PPD.
- Facturación electrónica automática/PAC.
- Variantes complejas dentro de un producto.
- Conversiones entre unidades (caja a pieza, rollo a metro).
- POS externo y sincronización con sistemas ajenos.
- Configuración de múltiples empresas.
- Recuperación de contraseña por correo.

## 2. Modelo operativo de inventario

### Estados físicos

Un registro de inventario por producto y almacén debe representar:

- `stock`: unidades físicamente presentes.
- `reserved`: unidades apartadas por pedidos activos.
- `sold_pending_delivery` o estado de movimiento: unidades confirmadas como venta pero no todavía entregadas.
- `available`: `stock - reserved` para el catálogo público.

Una unidad se convierte en venta al pagarse o al entregar efectivo a domicilio. La misma operación debe generar un movimiento de inventario.

### Operación reservada

- Al crear el pedido: se valida y reserva la cantidad.
- Al pagar o entregar efectivo a domicilio: la reserva pasa a venta y se conserva el historial.
- Al vencer o cancelar: la reserva se libera automáticamente.
- No se puede entregar una reserva sin convertirla a venta o registrar una excepción administrativa.

### Apartado entre almacenes

- Todos los almacenes activos de la sucursal venden.
- El apartado usa primero el A01 y después los almacenes por código ascendente.
- Una línea de pedido puede dividirse entre varios almacenes, pero debe registrar el almacén por cada renglón de suministro.
- El cambio de sucursal requiere vaciar o revalidar el carrito completo.

## 3. Reglas de pedido corregidas

| ID | Regla |
|---|---|
| RN-C01 | La sucursal se fija al elegir el catálogo y se guarda en el navegador. Al confirmar, el servidor vuelve a validar que la sucursal esté activa y vigente. |
| RN-C02 | El carrito conserva producto, unidad, cantidad y sucursal. Cambiar sucursal reemplaza el carrito después de mostrar la diferencia o vaciarlo. |
| RN-C03 | El servidor recalcula todos los precios, envíos, mínimos y totales; los valores del navegador son únicamente informativos. |
| RN-C04 | La creación del pedido es transaccional y concurrente: solo una solicitud puede reservar la última unidad disponible. |
| RN-C05 | Una línea decimal acepta máximo la precisión de la unidad, mínimo definido e incremento definido. Se valida en frontend y backend. |
| RN-C06 | La tienda cerrada impide crear pedidos, pero mantiene el catálogo visible. |
| RN-C07 | El límite antiabuso es 5 pedidos por teléfono por hora. El límite de IP sigue siendo configurable y no reemplaza el límite por teléfono. |
| RN-C08 | El reintento de tarjeta solo puede crear una preferencia nueva mientras el pedido esté pendiente y no haya vencido. |
| RN-C09 | Mercado Pago aprueba un pago solo si firma válida, pago aprobado, pedido existente y monto exacto coincidente. |
| RN-C10 | El mismo pago de Mercado Pago no puede aplicarse dos veces; el provider_payment_id es único. |
| RN-C11 | Si llega un pago aprobado después del vencimiento, el estado será `Pagado tras vencimiento` y exigirá decisión administrativa: surtir o reembolsar. |
| RN-C12 | Cancelar exige motivo obligatorio. Solo libera reserva si el pedido no se convirtió en venta. |
| RN-C13 | Un pedido entregado o cancelado no vuelve a cambiar su estado de entrega mediante acciones normales. |
| RN-C14 | Reembolsar una tarjeta requiere acción externa en Mercado Pago y confirmación administrativa de reembolso en el sistema. |
| RN-C15 | Las líneas del pedido conservan nombre, SKU, unidad, clave SAT, precio unitario y cantidad al momento de compra. |

## 4. Estados y expiraciones

| Método | Apartado | Vencimiento | Pago |
|---|---:|---|---|
| Tarjeta | Sí | 30 minutos | Automático por webhook |
| Efectivo en mostrador | Sí | 24 horas configurable | Manual al cobrar |
| Efectivo a domicilio | Sí | Sin vencimiento automático | Manual al entregar/cobrar |
| SPEI | Sí | 24 horas configurable | Manual al confirmar transferencia |

La entrega a domicilio en efectivo no debe permitir vencimiento automático. Debe haber una acción explícita de marcar entregado y pagado o mantener pendiente con una alerta operativa.

## 5. Seguridad y permisos

### Roles mínimos

| Rol | Permisos mínimos |
|---|---|
| Administrador | Todo, todas las sucursales, usuarios, roles y configuración global |
| Encargado | Pedidos, inventario, clientes y productos de su sucursal |
| Vendedor | Crear y cambiar pedidos y consultar clientes/productos de su sucursal |
| Almacenista | Consultar productos y registrar entradas/movimientos de inventario de su sucursal |

Los permisos son backend: la interfaz solo muestra acciones autorizadas. Si el usuario intenta una acción sin permiso, devuelve `403 Forbidden`.

### Aislamiento

- La sucursal del usuario se valida contra la base de datos en cada operación, no solo contra un claim.
- El filtro global de EF Core debe probarse con consultas directas, endpoints y movimientos de inventario.
- Administrador puede operar todas las sucursales.
- Los demás usuarios tienen exactamente una sucursal en esta versión.

### MFA y secretos

- MFA/TOTP **opcional y recomendable** para todos los usuarios, incluido el Administrador (D-56). Cada usuario la activa desde **Mi cuenta → Seguridad de mi cuenta**; mientras no la active puede trabajar normalmente. Una vez activa, el login pide el código de la app. Volverla obligatoria para el Administrador es una opción de configuración (`Auth:MfaObligatorioAdministrador`), apagada por defecto.
- No se permite una sesión compartida o credencial genérica.
- Las sesiones abiertas se invalidan al desactivar o cambiar permisos críticos.
- Mercado Pago, SMTP y claves de almacenamiento viven en secretos del entorno, nunca en PostgreSQL ni el repositorio.

## 6. Contrato público seguro

La superficie pública de PostgreSQL debe limitarse a:

- vistas públicas de lectura;
- `fn_crear_pedido`;
- `fn_consultar_pedido_token`;
- `fn_reintentar_pago`;
- `fn_registrar_pago_mp` validada por Nuxt;
- `fn_expirar_pedidos` ejecutada únicamente por el cron.

Toda función pública debe:

- estar protegida por permisos de ejecución específicos;
- fijar `search_path` seguro;
- validar sucursal, estado, existencia, precio y método;
- no aceptar totales calculados por el navegador;
- no devolver datos fiscales ni datos de otros clientes.

## 7. UX y checkout corregidos

### Proceso público

1. Mostrar el selector de sucursal antes del catálogo si existen varias.
2. Mostrar sucursal y tienda abierta/cerrada en el encabezado.
3. Mostrar disponibilidad y unidades antes del botón Agregar.
4. Mantener carrito con sucursal y cantidades válidas.
5. Mostrar checkout dividido visualmente en Entrega, Datos, Pago y Confirmación.
6. Mostrar domicilio solamente para entrega a domicilio.
7. Mostrar datos fiscales solamente al seleccionar “Necesito factura”.
8. Fijar el total visible y el costo de envío durante la revisión.
9. Confirmar Turnstile y privacidad antes de crear el pedido.
10. Mostrar seguimiento por el token, no por folio o teléfono.

### Componentes recomendados

- Tarjetas grandes para mostrador/domicilio.
- Stepper táctil con soporte decimal.
- Side panel o página dedicada para detalle de pedido en el admin.
- Badges de estado con texto, no solo color.
- Tabs o secciones plegables para datos fiscales y contactos.
- Confirmación modal para cancelar, reembolsar o desactivar dependencias críticas.
- Objetivos táctiles mínimos de 44×44 px.

### Estados vacíos y errores

- Stock insuficiente debe conservar el carrito y explicar qué cambió.
- Cambiar sucursal debe mostrar una decisión explícita: conservar compatibles o vaciar.
- La API pública caída debe mostrar una página funcional y recuperación manual, no una pantalla blanca.
- Los errores de campo deben mostrarse junto al campo y también resumirse en el formulario.

## 8. Catálogos corregidos

### Empresa y sucursal

- Agregar a la empresa: código postal fiscal, nombre comercial y logo.
- Agregar a la sucursal: dirección, teléfono, horario, enlace de mapa y código postal.
- Las zonas de entrega son por sucursal en esta versión.
- Las sucursales inactivas no aparecen para compra ni reparto.
- Desactivar sucursal exige desactivar sus almacenes y rechazar pedidos nuevos o pendientes, salvo decisión operativa registrada.

### Clientes

- El cliente se crea desde la web solo al marcar “Necesito factura” y usar teléfono nuevo.
- Cliente existente por teléfono no modifica sus datos fiscales desde la web.
- RFC real único; un teléfono pertenece a un cliente principal o contacto.
- Contactos pendientes requieren aprobación administrativa antes de usarse para facturación.
- Los datos fiscales del pedido son una copia inmutable del momento de la compra.
- La venta sin factura no crea cliente y entra en factura global.
- La política de retención debe anonimizar datos personales después de 2 años, salvo obligación fiscal o proceso abierto; falta la confirmación legal final.

### Productos

- Implementar solo productos separados para variantes de tamaño o presentación.
- No incluir marca ni modelo obligatorios; se pueden agregar solo si la importación existente los contiene.
- Agregar bandera interna opcional “Vender en línea: sí/no”.
- Agregar costo solo si el negocio confirma que se mantendrá y auditará.
- Existencia mínima por almacén es alta prioridad operativa y debe implementarse con alerta.
- El catálogo público no expone código de barras, costo, claves SAT ni datos de auditoría.

## 9. Decisiones operativas para cerrar antes de construir

Las siguientes políticas quedan con la propuesta recomendada:

| Tema | Recomendación por defecto |
|---|---|
| POS y mostrador | Una sola fuente de inventario: todo movimiento físico debe registrarse en el sistema. |
| Variantes | Producto separado por medida, salvo que pruebas confirmen una necesidad estable de variantes. |
| Zonas | Por sucursal. |
| Menú público | Fijo: Inicio, Productos y Carrito. |
| Notificaciones | Pedidos pagados o nuevos generan aviso sonoro del admin y notificación por WhatsApp o Telegram fuera del proceso principal. |
| Devoluciones | Política pública configurable en contenido/aviso; fuera del núcleo técnico inicial. |
| Facturación | Datos fiscales en la versión 1; timbrado CFDI en la versión 2. |

## 10. Criterios de aceptación consolidados

- Dos clientes no pueden reservar simultáneamente la última unidad disponible.
- Cambiar sucursal revalida y corrige el carrito antes de confirmar.
- Publicar un producto exige categoría, precio, unidad, clave SAT, objeto de impuesto y tasa aplicable.
- Crear pedido recalcula precio y existencias en el servidor.
- Un webhook aprobado no cambia un pedido dos veces.
- Pago vencido recibido tarde queda como “Pagado tras vencimiento”.
- Cancelar un pedido activo libera existencias una sola vez.
- Un usuario no puede consultar ni modificar una sucursal ajena.
- Un usuario desactivado pierde acceso inmediatamente.
- El seguimiento público solo funciona con token válido.
- El cliente sin factura no crea un registro en el catálogo de clientes.
- Toda desactivación que tenga dependencias activas debe advertirlas o impedirla.
- Los movimientos de inventario conservan sucursal, almacén, producto, cantidad, motivo, usuario y timestamp.

## 11. Orden de implementación recomendado

1. Migraciones, roles, sucursales y aislamiento.
2. Empresa, sucursales, almacenes y permisos.
3. Productos, unidades, categorías e inventario por almacén.
4. Creación transaccional de pedido y pruebas de concurrencia.
5. Checkout público, carrito y seguimiento.
6. Webhook y conciliación de pagos.
7. Administración de pedidos e inventario.
8. Clientes fiscales y contactos pendientes.
9. Pruebas de seguridad, restauración y carga.
10. Documentación operativa y despliegue.
