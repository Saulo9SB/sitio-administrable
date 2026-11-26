# Análisis funcional de procesos — Sitio administrable y tienda

## 1. Clasificación general

**Proceso parcialmente definido.** Los documentos cubren con bastante detalle el contenido, la tienda, el inventario, los clientes y los catálogos. El proyecto es viable como diseño funcional, pero todavía no tiene una especificación cerrada de varios flujos críticos: asignación de sucursal al pedido público, permisos granulares, configuración fiscal, recuperación de pagos y manejo de errores operativos.

## 2. Objetivo de negocio

Permitir que una organización administre el contenido público, catálogo, sucursales, almacenes, clientes y pedidos sin intervenir el código; ofrecer una compra rápida sin cuenta; mantener el inventario por sucursal; y gestionar pago y entrega desde el panel administrativo.

## 3. AS-IS

No existe una implementación comprobada en el workspace. Actualmente los documentos son borradores de definición. Los procesos siguientes están diseñados, pero no validados mediante código ni pruebas:

- Administración de Home, secciones, footer y usuarios.
- Creación de pedidos y apartado de inventario.
- Pagos con Mercado Pago, efectivo y SPEI.
- Gestión de sucursales, almacenes y roles.
- Alta de productos, unidades, categorías y clientes.
- Seguimiento público mediante token.

## 4. Alcance y actores

| Actor | Responsabilidad | Dependencias |
|---|---|---|
| Administrador | Configurar, vender, facturar y administrar todo | Sesión, permisos, sucursal opcional |
| Usuario de sucursal | Operar pedidos e inventario de su sucursal | Claim de sucursal y permisos |
| Cliente visitante | Comprar sin cuenta y seguir su pedido | Catálogo, sucursal, inventario y pago |
| Mercado Pago | Autorizar tarjeta y enviar avisos | Firma, API, external_reference |
| Cron/Sistema | Expirar pedidos y mantener activa la BD | Funciones PostgreSQL y credenciales |

## 5. Flujo principal TO-BE: compra

```mermaid
flowchart TD
    A[Elegir sucursal] --> B[Explorar catálogo]
    B --> C[Agregar al carrito]
    C --> D{Sucursal e inventario disponibles}
    D -- No --> E[Corregir carrito]
    D -- Sí --> F[Completar checkout]
    F --> G[Revalidar precio, cantidad y inventario]
    G --> H{Datos válidos}
    H -- No --> I[Mostrar errores por campo]
    H -- Sí --> J{Antibot y límites válidos}
    J -- No --> K[Rechazar o solicitar reintento]
    J -- Sí --> L[fn_crear_pedido]
    L --> M{Método de pago}
    M -- Tarjeta --> N[Crear preferencia MP]
    M -- Efectivo/SPEI --> O[Confirmar instrucciones]
    N --> P[Webhook firmado] --> Q[Consultar pago en MP]
    Q --> R[fn_registrar_pago_mp]
    O --> S[Página de seguimiento]
    R --> S
```

## 6. Hallazgos funcionales

### Implementado en documentos

- Estados separados de pago y entrega.
- Apartado con vencimiento y liberación.
- Precios recalculados en el servidor.
- Sucursal obligatoria en pedido y existencias por almacén.
- Datos fiscales opcionales en checkout.
- Catálogos empresariales y clientes relacionados por teléfono/RFC.
- Alta rápida de producto en estado borrador.

### Pendiente

- **Asignación de sucursal:** no está definido si la sucursal elegida es establecida antes de navegar, persistida y validada nuevamente al confirmar.
- **Cobertura de entrega:** una zona global o por sucursal sigue abierta.
- **Disponibilidad de inventario:** no se define qué ocurre si el cliente cambia de sucursal teniendo un carrito existente.
- **Políticas operativas:** horario, límite de efectivo a domicilio, devoluciones y cancelaciones.
- **Permisos:** D-28 define roles, pero PE-13 deja sin especificar qué puede hacer cada permiso.
- **Facturación:** el alcance CFDI/PAC queda abierto y no debería confundirse con datos fiscales.
- **Sincronización de mostrador:** no está definido si existe o no un sistema POS que venda sobre la misma existencia.
- **Notificaciones:** el cliente recibe seguimiento por enlace, pero no existe regla de avisos automáticos a la tienda.

### No definido — requiere confirmación

- Flujo para cancelar un pedido vencido con pago tardío.
- Flujo para reembolsar tarjeta y devolver inventario.
- Cuándo se descuenta definitivamente la existencia: al pagar, al entregar o en ambos según el método.
- Reintento de tarjeta después de una preferencia rechazada.
- Qué sucursal atiende un pedido público si solo existe una sucursal inactiva o no disponible.
- Retención/anónimización de datos personales de clientes.
- Política de reactivación automática de clientes inactivos.
- Qué ocurre con el carrito al expirar uno o varios artículos.

## 7. Reglas actuales con riesgos

| ID | Riesgo o ambigüedad |
|---|---|
| RN-T04/RN-T05 | “Existencia − apartado” y “descuenta al pagar” pueden representar dos modelos incorrectos si no se distingue stock físico, reservado y vendido. |
| D-29 | Apartar por A01 y luego otros almacenes es viable, pero no define si una línea puede dividirse ni cómo se registra en inventario. |
| RN-T15 | Entregado/cancelado no cambian, pero no impide reembolsos, ajustes postventa o correcciones de facturación. |
| RN-CL16 | El contacto pendiente no debe permitir facturar sin aprobación; falta criterio de rechazo y expiración. |
| RN-CL13 | Datos fiscales capturados quedan como copia, pero falta definir qué se usa si existen diferencias con el cliente. |
| RN-PR04 | Impide publicar sin datos obligatorios; también debe impedir desactivar datos usados por publicaciones existentes. |

## 8. Riesgos operativos

1. **Sobreventa entre sucursales o almacenes:** requiere transacción, bloqueo de existencias y asignación determinista dentro de `fn_crear_pedido`.
2. **Inconsistencia de inventario físico:** si mostrador y tienda tienen dos operaciones distintas, el disponible puede ser falso.
3. **Pago aprobado después del vencimiento:** debe existir una decisión auditable entre surtir, reembolsar o pedir confirmación.
4. **Fuga de datos de clientes:** el sitio público no debe exponer teléfono, nombre fiscal o historial por consultas arbitrarias.
5. **Fraude con token:** el token de seguimiento es una credencial compartida; debe ser impredecible y revocable si existiera la necesidad.
6. **Errores de CFDI:** facturar desde datos copiados no validados puede producir rechazos y devoluciones.

## 9. Recomendaciones y criterios de aceptación

### Pedido público

- **Dado** un pedido válido, **cuando** dos clientes compran el último disponible, **entonces** solo una transacción crea el apartado y la otra recibe el mensaje de existencia insuficiente.
- **Dado** un cambio de sucursal, **cuando** el carrito contiene productos, **entonces** se revalida disponibilidad y se exige confirmar cantidades o vaciar los incompatibles.
- **Dado** un pedido creado, **cuando** vence sin pago aplicable, **entonces** el estado de pago cambia a Vencido y se liberan las reservas una sola vez.
- **Dado** un webhook de Mercado Pago, **cuando** el pago es aprobado y el monto coincide, **entonces** se registra una sola vez y se actualiza el pedido.
- **Dado** un pago aprobado después del vencimiento, **cuando** llega el webhook, **entonces** el pedido pasa a Pagado tras vencimiento y requiere decisión administrativa.

### Inventario

- Toda entrada, ajuste, reserva, venta y liberación debe guardar sucursal, almacén, producto, cantidad, motivo, usuario o sistema y timestamp.
- Las cantidades decimales deben validar unidad, mínimos, incrementos y precisión antes de crear el pedido.
- La desactivación de sucursal, almacén o unidad debe verificar dependencias activas.

### Clientes y facturación

- El cliente nunca se crea sin `Necesito factura` y teléfono nuevo, salvo alta manual administrativa.
- Un teléfono o RFC existente no puede ser sobrescrito desde la web.
- Un contacto pendiente no puede usarse para emitir CFDI hasta confirmar su vínculo.
- Los datos fiscales del pedido deben conservarse como copia del momento de compra.

## 10. Orden recomendado de implementación

1. Consolidar modelo de sucursal, inventario y apartados.
2. Implementar contrato mínimo de `fn_crear_pedido` y pruebas de concurrencia.
3. Completar checkout y estados de error.
4. Implementar administración de pedidos e inventario.
5. Implementar webhook idempotente de pagos.
6. Definir permisos y pruebas de aislamiento por sucursal.
7. Implementar facturación únicamente después de definir el PAC y el alcance fiscal.

## 11. Supuestos explícitos

- El inventario físico de mostrador se registrará en el mismo sistema o se integrará mediante proceso validado.
- Cada sucursal opera con uno o varios almacenes activos.
- El usuario público elige una sucursal antes de confirmar, si existen varias.
- El CFDI no forma parte obligatoria de la versión mínima de tienda.
