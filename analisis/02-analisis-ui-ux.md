# Análisis UI/UX — Sitio público y administración

## 1. Resumen ejecutivo

El proyecto tiene una estructura funcional clara: público orientado a compra rápida y administración orientada a operación. La propuesta reduce pasos en el checkout y separa el trabajo por sucursal. Los principales riesgos son la complejidad del checkout con sucursal y facturación, la operación intensiva de pedidos en el admin y la fragmentación de pantallas administrativas en catálogos y estados dependientes.

## 2. Interfaces públicas

### Navegación principal

- **Problema:** el menú fijo en móvil usa el patrón hamburguesa, pero no muestra sucursal ni estado de tienda cerrada.
- **Recomendación:** mantener Inicio, Productos y carrito visibles; mostrar sucursal como selector secundario debajo del encabezado solo cuando haya varias activas.
- **Justificación:** el usuario debe saber dónde se apartará su pedido antes de agregar productos.

### Catálogo

- **Fortaleza:** cuadrícula con foto, nombre, descripción, precio y cantidad es apropiada para búsqueda rápida.
- **Problemas:** puede haber tarjetas muy densas en móvil, falta una jerarquía visual clara para disponibilidad y los controles −/+ pueden ser pequeños.
- **Recomendaciones:**
  - Mostrar disponibilidad antes del CTA.
  - Usar objetivo táctil mínimo de 44×44 px.
  - Mantener el total de tarjeta estable para evitar saltos.
  - Usar un stepper de cantidad compatible con unidades decimales.
  - En “Agotado”, quitar la interacción y conservar el resumen visual.

| Campo/estado | Validación UI | Capa | Justificación |
|---|---|---|---|
| Cantidad | Mínimo, incremento y decimales de unidad | Front y back | Evita valores inválidos y solicitudes rechazadas |
| Disponibilidad | Revalidar al agregar y al confirmar | Front y back | Reduce errores por cambios concurrentes |
| Sucursal | Debe estar activa y elegir almacenes disponibles | Front y back | Evita agregar stock fuera de la sucursal |
| Tienda cerrada | Mostrar mensaje y deshabilitar Confirmar | Front y back | Explica por qué no se acepta el pedido |

### Checkout

El checkout de una página es apropiado. Debe dividirse visualmente en pasos o secciones, sin navegación extensa.

- **Entrega:** Mostrador/Domicilio como tarjetas grandes y un resumen claro del costo.
- **Datos:** nombre y teléfono siempre visibles; domicilio solo para entrega.
- **Factura:** usar disclosure o panel secundario. “Necesito factura” debe aparecer antes de los datos fiscales y no interrumpir a quien no necesita factura.
- **Pago:** mostrar un resumen fijo y advertir que la tarjeta continúa en Mercado Pago.
- **Confirmación:** el botón debe ser el último elemento y mostrar progreso después de pulsarlo.

#### Validaciones faltantes

| Campo | Validación faltante | Capa | Justificación |
|---|---|---|---|
| Teléfono | 10 dígitos, normalizar +52/espacios/guiones | Ambas | Reduce rechazos y duplicados |
| Nombre | 3–100 caracteres | Ambas | Evita datos incompletos |
| Correo | Formato válido y normalización | Ambas | Garantiza factura y contacto válidos |
| Dirección | Zona activa, calle, número, colonia y referencias | Ambas | Permite entregar y calcular costo |
| RFC | Formato y longitud por persona, mayúsculas | Ambas | El SAT rechaza datos incorrectos |
| C.P. | 5 dígitos y colonia seleccionada o “Otra” | Ambas | Asegura datos fiscales y entrega |
| Aviso | Checkbox obligatorio aceptado | Ambas | Evita conservar datos sin consentimiento |
| Turnstile | Resultado vigente antes de confirmar | Back obligatorio, front como UX | Previene abusos de bots |

### Seguimiento

- Usar el token como ruta, sin mostrar folio como clave.
- Mostrar los estados de pago y entrega por separado.
- Evitar transportes de estado ambiguos como “Pagado” sin explicar si está listo o entregado.
- Proveer instrucciones específicas según pago y entrega.
- El botón de WhatsApp debe conservar un mensaje corto y prellenado.

## 3. Administración

### Navegación

El menú propuesto mezcla gestión de contenido y operación comercial. Recomendar una estructura con grupos:

1. Contenido: Inicio, Secciones, Footer.
2. Operación: Pedidos, Inventario, Productos.
3. Catálogos: Empresas, Sucursales, Almacenes, Clientes, Categorías, Unidades.
4. Administración: Usuarios, Roles, Configuración.

El menú debe usar badges para pedidos nuevos y un indicador visible de sucursal activa. Para usuarios no Administrador, la sucursal seleccionada debe mostrarse como contexto persistente, no como selector editable si el backend ya aplica el claim.

### Pedidos

La pantalla de pedidos es la principal operación. Debe priorizar:

- Folio y hora.
- Cliente y teléfono.
- Estados de pago y entrega.
- Método y total.
- Acciones rápidas.

Usar una tabla de escritorio y tarjetas compactas en móvil. Las acciones no deben quedarse ocultas en una fila ambigua.

Agregar confirmaciones para cancelar, reembolsar y cambiar estados irreversibles. Mostrar advertencias cuando un pedido vencido tiene pago tardío o existen pocas existencias para surtir.

| Componente actual | Recomendado | Justificación |
|---|---|---|
| Tabla extensa de pedidos | Tabla + detalle side panel | Ver detalle sin perder filtros |
| Estados como texto | Badges con etiquetas y color secundario | Reconocimiento rápido; siempre acompañados de texto |
| Modales largos de pedido | Side panel de 720 px o página dedicada | Permite ver datos, historial y acciones |
| Botón único Cancelar | Confirmación con motivo obligatorio | Evita cancelaciones accidentales |
| Buscar por varios campos | Un campo con filtros desplegados | Reduce carga visual inicial |

### Productos

- Mantener la alta rápida como modal corto o página lateral.
- Dividir edición en General, Imágenes, Datos SAT e Inventario.
- Mostrar una lista de faltantes antes de publicar.
- Usar una alerta persistente si el producto fue publicado y un cambio obligatorio deja el estado incompleto.
- El buscador debe aceptar nombre, SKU y código de barras sin cambiar de modo.

### Inventario

La pantalla debe presentar siempre existencias físicas, apartadas y disponibles por separado. Evitar un solo número cuando el usuario necesita decidir si puede vender.

Usar una entrada de ajuste con motivo obligatorio y vista previa del efecto. No permitir desactivar el A01 ni unidades dependientes sin explicar la regla.

### Empresas y sucursales

- Empresa como formulario único, como se propone.
- Sucursal como lista maestra/detalle, con almacenes visibles dentro del detalle.
- Mostrar A01 con etiqueta Principal y bloquear visualmente acciones prohibidas.
- Desactivar sucursal debe mostrar qué ocurrirá con sus almacenes y si existen pedidos pendientes.

### Clientes

- No usar un formulario único excesivamente largo sin secciones.
- Separar identificación, fiscal, domicilio y contactos mediante secciones plegables o tabs.
- “Cliente genérico” debe dejar claro que los datos fiscales son públicos generales y están bloqueados.
- Al crear por web, marcar “Datos por revisar” con una acción clara de confirmar o rechazar.
- El contacto pendiente debe indicar explícitamente qué teléfono, qué cliente y qué revisión falta.

## 4. Accesibilidad

- Etiquetas visibles en todos los campos; placeholders no reemplazan etiquetas.
- Contraste AA, foco visible y navegación completa por teclado.
- Mensajes de error asociados al campo mediante `aria-describedby`.
- No representar un estado solo por color.
- Notificaciones con texto persistente además de sonido.
- Imágenes con alt real; caption no sustituye texto alternativo.
- Diseños de 360 px sin desplazamientos horizontales.
- Evitar carouseles automáticos sin controles de pausa.

## 5. Diagramas UX

```mermaid
stateDiagram-v2
    [*] --> Catálogo
    Catálogo --> Carrito: agregar
    Carrito --> Checkout: continuar
    Checkout --> Sucursal: elegir si aplica
    Sucursal --> Entrega: validar zona
    Entrega --> Datos
    Datos --> Pago
    Pago --> Validacion: confirmar
    Validacion --> Errores: datos/inventario inválidos
    Errores --> Datos
    Validacion --> PedidoCreado
    PedidoCreado --> MercadoPago: tarjeta
    PedidoCreado --> Seguimiento: efectivo/SPEI
    MercadoPago --> Seguimiento
```

## 6. Conclusiones

### Prioridad alta

1. Definir sucursal antes de catálogo y mantenerla visible.
2. Simplificar checkout y validaciones por condición.
3. Diseñar inventario disponible/apartado/vendido claramente.
4. Hacer pedidos el centro operativo del admin.
5. Separar datos fiscales opcionales sin confundirlos con el flujo básico.

### Próximos pasos

- Crear prototipos de catálogo, carrito, checkout y detalle de pedido.
- Probar con usuarios reales los flujos de mostrador y domicilio.
- Ejecutar pruebas de teclado y 360 px.
- Validar mensajes de error, stock insuficiente y pagos tardíos.
