# Prompt para Claude Design — Sistema de diseño UI/UX

> Copia todo lo que está debajo de la línea y pégalo en Claude Design.

---

Eres un diseñador de producto senior (UI + UX). Diseña el **sistema de diseño completo** y las **pantallas clave** de un producto que tiene dos aplicaciones:

1. **Sitio público + tienda en línea**: lo usan los clientes de una ferretería en México.
2. **Panel de administración**: lo usa el personal del negocio para manejar el contenido del sitio, los pedidos, el inventario y los catálogos.

Todo el texto de la interfaz va en **español de México (es-MX)**. Los precios van en pesos mexicanos con este formato: `$1,189.00`.

## 1. Contexto del negocio

- **Quién lo usa:** una ferretería local con **una o varias sucursales**. Cada sucursal tiene uno o más almacenes. El almacén principal, `A01`, es obligatorio y no se puede borrar.
- **Objetivo del sitio:** una persona sin conocimientos técnicos debe poder cambiar el contenido del sitio sin tocar código.
- **Objetivo de la tienda:** compra rápida "como en el mostrador". El cliente compra **como invitado**: no hay cuentas ni login para clientes.
- **Usuarios del sitio público:** gente de la zona, que en su mayoría compra desde el **celular** (Android de gama media, con datos móviles). Suelen saber qué necesitan ("cable calibre 12, 15 metros") y quieren encontrarlo, apartarlo y pagar o recogerlo.
- **Usuarios del admin:** personal de mostrador y de almacén, encargados de sucursal y el dueño. Usan una PC en el mostrador y a veces el celular. Atienden pedidos en tiempo real, mientras hay clientes enfrente.
- **No hay guía de marca todavía.** Propón una identidad visual **neutra y fácil de cambiar** con tokens: color primario, acento, tipografía y logo. Debe sentirse confiable, práctica y local, no un e-commerce de lujo. El cliente final pondrá su logo y sus colores después.

## 2. Alcance de la versión 1

**Sí entra:**
- Sitio administrable: Inicio (hero), secciones de contenido y footer.
- Catálogo, carrito, checkout y seguimiento del pedido.
- Métodos de pago:
  - tarjeta, con Mercado Pago Checkout Pro (redirige a Mercado Pago);
  - efectivo en mostrador;
  - efectivo a domicilio;
  - transferencia SPEI, con confirmación manual.
- Inventario por sucursal y almacén.
- Pedidos con **dos estados independientes**, uno de pago y otro de entrega.
- Usuarios, roles y permisos.
- Catálogos: empresa, sucursales, almacenes, clientes, categorías, unidades de medida y productos.
- Captura de datos fiscales para solicitar factura (manual).

**No entra (no lo diseñes):**
- cuentas de cliente;
- facturación electrónica automática (timbrado CFDI);
- crédito;
- variantes de producto (cada medida es un producto aparte);
- conversiones de unidades;
- POS externo;
- varias empresas;
- recuperación de contraseña por correo.

## 3. Restricciones técnicas (el diseño debe poder construirse con esto)

| App | Tecnología | Qué implica para el diseño |
|---|---|---|
| Admin (`admin-web`) | Vue 3 + **PrimeVue 5, tema Aura** + PrimeIcons | Diseña **sobre los componentes de PrimeVue**: DataTable, Drawer, Dialog, Tabs, Stepper, Tag, Toast, InputNumber, Select, AutoComplete, FileUpload, ConfirmDialog, etc. Entrega los tokens como **design tokens de PrimeVue/Aura**: primitivos → semánticos → por componente. Modo oscuro con la clase `.app-dark`. |
| Sitio público (`public-web`) | Nuxt 4 con SSR en Cloudflare Pages | Componentes propios y ligeros, sin librería de UI pesada. Le importan el SEO, el rendimiento (LCP < 2.5 s en 4G) y las imágenes WebP responsivas (400/800/1600 px). CSP estricta: **nada de scripts ni estilos inline de terceros**, y solo fuentes autoalojadas o de sistema. |

**Lo que ya existe en el admin** (mantén la estructura y mejora lo visual):
- Layout con menú lateral fijo en escritorio. Por debajo de **992 px** el menú pasa a un Drawer que abre un botón ☰.
- Enlace "Saltar al contenido".
- Páginas 403 ("No tienes permiso") y 404.
- El menú muestra cada opción según los permisos del usuario.

## 4. Requisitos de accesibilidad y responsivo (obligatorios)

- **WCAG 2.2 AA**: contraste mínimo 4.5:1 en texto y 3:1 en componentes; foco siempre visible; todo se puede hacer con teclado.
- **Áreas táctiles de al menos 44×44 px.**
- **360 px de ancho sin scroll horizontal**, en las dos apps.
- **Ningún estado se comunica solo con color.** Los badges siempre llevan texto y, si aplica, un icono.
- Cada campo tiene su etiqueta visible; el placeholder no sustituye a la etiqueta.
- Errores de validación:
  - junto al campo, ligados con `aria-describedby`;
  - y además un **resumen arriba del formulario**, con enlaces a cada campo.
- Los carruseles no avanzan solos sin un control de pausa.
- Las imágenes llevan `alt` real; la leyenda no lo sustituye.
- Las notificaciones sonoras siempre van acompañadas de un aviso visual que se queda en pantalla.
- Hay que respetar `prefers-reduced-motion`.

## 5. Entregables que necesito

### 5.1 Fundamentos del sistema (tokens)
- **Color:**
  - primitivos;
  - semánticos (fondo, superficie, texto, borde, primario, éxito, advertencia, peligro, información);
  - **paleta de estados del pedido** (sección 7);
  - modo claro y modo oscuro, ambos con su contraste verificado.
- **Tipografía:** escala para títulos, cuerpo, etiquetas y **cifras tabulares** para precios y cantidades. Usa una fuente libre que se pueda autoalojar.
- **Espaciado, radios, elevación, bordes, breakpoints** (360 / 768 / 992 / 1280) y **movimiento** (duraciones y curvas).
- **Iconografía:** PrimeIcons en el admin; en el sitio público, un set compatible.
- Formato de entrega: una tabla de tokens más JSON o CSS variables. Indica cómo cambiar el primario y el acento para aplicar la marca del cliente.

### 5.2 Biblioteca de componentes
Para cada componente: anatomía, variantes, estados (normal, hover, foco, activo, deshabilitado, cargando, error) y uso correcto e incorrecto.

**Compartidos:**
- botones (primario, secundario, texto, peligro, solo icono);
- campos de texto, select, autocomplete, checkbox y radio como **tarjeta grande**;
- textarea, carga de imágenes con progreso;
- badges de estado, alertas en línea, toast, diálogo de confirmación;
- skeletons, estado vacío, paginación y "Cargar más".

**Sitio público:**
- encabezado con logo, Inicio, Productos, buscador y carrito con contador;
- indicador de sucursal y de tienda abierta o cerrada;
- selector de sucursal;
- tarjeta de producto (normal, "Últimas N piezas", **Agotado**);
- **stepper de cantidad** con soporte decimal para granel ("1.5 m", "0.250 kg"), con mínimo, incremento y precisión según la unidad;
- línea de carrito, resumen de compra fijo;
- tarjetas de método de entrega y de pago;
- disclosure "Necesito factura";
- timeline de estados del pedido;
- bloque de instrucciones SPEI con botón "Copiar CLABE";
- botón de WhatsApp;
- secciones de contenido en 3 diseños: **cuadrícula**, **carrusel** e **imagen + texto alternado**;
- lightbox;
- footer.

**Admin:**
- layout con menú lateral agrupado, con badge de pedidos nuevos y la sucursal activa como contexto fijo;
- tabla de datos con filtros desplegables que en móvil se convierte en tarjetas;
- **panel lateral de detalle** (unos 720 px);
- tabs de edición;
- lista de "lo que falta para publicar";
- campo de ajuste de inventario con vista previa del efecto;
- historial de cambios (quién y cuándo);
- editor de orden con arrastrar y soltar más botones subir/bajar como alternativa accesible.

### 5.3 Pantallas clave
Cada pantalla en **móvil (360 px) y escritorio (1280 px)**, con estados vacíos, de carga y de error.

**Sitio público** (rutas reales):
1. `/` **Inicio**: hero a todo el ancho con título y objetivo, secciones del admin en el orden que se eligió, y footer. Los campos vacíos no se muestran.
2. **Selector de sucursal**: aparece antes del catálogo **solo si hay más de una sucursal activa**. La elección se recuerda.
3. `/productos` **Catálogo**:
   - categorías, buscador (no distingue acentos) y orden por relevancia, precio o nombre;
   - cuadrícula de 24 en 24;
   - la disponibilidad se ve **antes** del botón Agregar.
   - El estado de la búsqueda vive en la URL.
4. `/productos/{slug}` **Detalle**: hasta 5 fotos, descripción, precio, unidad, existencias y Agregar.
5. `/carrito` **Carrito**. Incluye el caso "cambié de sucursal": se muestra la diferencia y el usuario decide si conserva los productos compatibles o vacía el carrito.
6. `/checkout` **Finalizar compra**: una sola página dividida en **Entrega → Datos → Pago → Confirmación**.
   - **Entrega:** mostrador o domicilio. A domicilio se elige zona y se ven el costo y el mínimo de compra.
   - **Datos:** nombre y teléfono obligatorios; correo y nota opcionales. La dirección aparece solo para entrega a domicilio. La colonia se elige de una lista según el C.P., con opción "Otra".
   - **"Necesito factura":** al marcarla aparecen RFC, razón social, régimen fiscal, uso CFDI (filtrado según el régimen), C.P. y correo. **No debe estorbar** a quien no necesita factura.
   - **Pago:** solo los métodos activos. Con tarjeta se avisa que el pago continúa en Mercado Pago.
   - **Confirmación:** resumen con total y envío fijos, casilla de aviso de privacidad, Cloudflare Turnstile y botón "Confirmar pedido" con estado de progreso.
   - **Caso de error:** "algo cambió". Si el precio o la existencia cambiaron, se muestra la diferencia, se conserva el carrito y se pide confirmar de nuevo.
   - **Caso tienda cerrada:** el catálogo sigue visible y Confirmar queda deshabilitado con un mensaje.
7. `/pedido/{token}` **Seguimiento** (sin login):
   - folio, productos y totales;
   - **estado de pago y estado de entrega por separado**;
   - instrucciones según el caso: datos SPEI, dirección, horario y fecha límite para recoger, o "Reintentar pago" si la tarjeta fue rechazada;
   - botón "Enviar mi pedido por WhatsApp".
8. `/aviso-de-privacidad`, una página 404 y una **página de "servicio no disponible"** útil, nunca una pantalla en blanco.

**Admin:**
1. **Login.** Incluye la verificación **MFA/TOTP** (opcional, D-56; se activa en Mi cuenta → Seguridad de mi cuenta) y el cambio de contraseña obligatorio en el primer acceso.
2. **Inicio / resumen del día:** pedidos, total vendido por método de pago, pendientes y alertas de existencia mínima.
3. **Pedidos** (la pantalla operativa principal):
   - tabla con folio, hora, cliente, teléfono, total, método de pago, estado de pago, tipo de entrega, estado de entrega y acciones rápidas;
   - búsqueda en un solo campo más filtros desplegables;
   - se actualiza cada 30 s con **aviso visual y sonoro** de pedidos nuevos o recién pagados.
4. **Detalle de pedido** en panel lateral:
   - cliente, entrega, productos con el precio del momento de la compra, pago e historial;
   - acciones: marcar pagado (con referencia), avanzar la entrega según el flujo permitido, **cancelar con motivo obligatorio**, llamar, WhatsApp e imprimir la nota;
   - caso especial **"Pagado tras vencimiento"**: el usuario decide entre surtir o reembolsar.
5. **Productos:**
   - lista con un buscador que acepta nombre, SKU o código de barras escaneado, y columna "Falta";
   - **alta rápida** con solo imagen y nombre, que queda como Borrador;
   - edición con tabs General, Imágenes, Datos SAT, Inventario e Historial;
   - **lista de faltantes** antes de publicar.
6. **Inventario:** por producto y almacén se muestran **existencia física, apartado y disponible por separado**. Incluye entrada de mercancía y ajuste con motivo y vista previa, historial de movimientos y alertas de mínimo.
7. **Contenido del sitio:**
   - editor del Inicio (hero con alt, título, objetivo y vista previa);
   - lista de secciones ordenable, con miniatura, número de imágenes y visible/oculta;
   - editor de sección: diseño en cuadrícula, carrusel o alternado; imágenes con leyenda y alt;
   - editor del footer con vista previa: contacto, redes ordenables, WhatsApp, horario, copyright y aviso.
8. **Catálogos:**
   - Empresa: formulario único.
   - Sucursales: maestro/detalle con sus almacenes dentro; `A01` aparece marcado como "Principal" y protegido.
   - Clientes: secciones de identificación, datos fiscales, domicilio y contactos. Muestra "Datos por revisar" y contactos pendientes con las acciones Confirmar y Rechazar. El cliente genérico aparece bloqueado.
   - Categorías con datos SAT sugeridos.
   - Unidades de medida.
9. **Configuración de la tienda:**
   - zonas de entrega por sucursal;
   - métodos de pago activos;
   - datos SPEI;
   - tiempos de vencimiento;
   - WhatsApp de pedidos;
   - umbral de "pocas existencias";
   - interruptor **tienda abierta/cerrada** con su mensaje.
10. **Usuarios y roles:** activar y desactivar (no se eliminan), restablecer contraseña y matriz de permisos por rol. Los roles base son Administrador, Encargado, Vendedor y Almacenista.
11. **403, 404** y **sesión expirada**: la sesión expira tras 30 minutos de inactividad.

### 5.4 Flujos y microcopy
- Diagramas de flujo para: elegir sucursal → catálogo → carrito → checkout → pago → seguimiento; y "atender un pedido" en el admin.
- Textos de botones, errores, estados vacíos y confirmaciones, en un tono **cercano, claro y breve**, tratando al cliente de "tú".
- Ejemplos de confirmación:
  - "¿Cancelar el pedido F-000231? Se regresarán 3 productos al inventario. Motivo (obligatorio): ___"
  - "¿Eliminar la sección 'Nuestros servicios' y sus 6 imágenes?"

## 6. Reglas de UX que el diseño debe respetar

- La **sucursal se elige antes** de agregar productos y queda **siempre visible** en el encabezado, junto con el estado tienda abierta o cerrada.
- Al cambiar de sucursal, el carrito se revalida o se vacía; el usuario siempre decide de forma explícita.
- Los precios y totales del navegador son informativos; el servidor recalcula. El diseño debe prever el mensaje "el precio cambió".
- El menú público es fijo: Inicio, Productos y Carrito.
- En el admin, cada usuario ve solo **su sucursal**, que aparece como contexto fijo y no como selector. Solo el Administrador ve todas y puede cambiar de sucursal.
- La interfaz **solo muestra las acciones permitidas**. No muestres botones deshabilitados sin explicar por qué.
- Las acciones irreversibles (cancelar, reembolsar, desactivar algo con dependencias) piden confirmación y explican sus consecuencias.
- Un producto en Borrador no llega a la tienda. Para publicarlo necesita categoría, precio, unidad, clave SAT, objeto de impuesto y tasa.
- El catálogo público **no muestra** código de barras, costo, claves SAT ni datos de auditoría.

## 7. Estados que necesitan badge (texto + color + icono)

| Tipo | Estados |
|---|---|
| Pago | Pendiente · Pagado · Vencido · **Pagado tras vencimiento** (requiere acción) · Reembolsado |
| Entrega | Nuevo · En preparación · Listo para recoger · En camino · Entregado · Cancelado |
| Producto | Borrador · Publicado · Inactivo · Agotado · Pocas existencias |
| Tienda | Abierta · Cerrada |
| Cliente / contacto | Datos por revisar · Contacto pendiente · Genérico (bloqueado) |
| Usuario | Activo · Inactivo |

## 8. Datos de ejemplo para los mockups

- **Productos:**
  - Martillo de uña 16 oz, $189.00, pieza;
  - Pinzas de presión 10", $245.00, **agotado**;
  - Cable THW calibre 12, $18.50 por metro, se vende desde 0.5 m en incrementos de 0.5;
  - Clavo estándar 2½", $42.00 por kg, granel con 3 decimales;
  - Desarmador de cruz #2, $65.00.
- **SKU:** `P-000123`. **Folio:** `F-000231`.
- **Sucursales:** "Centro" y "Las Torres".
- **Zonas:** "Centro: envío $40, mínimo $300" y "Fraccionamientos norte: envío $70, mínimo $500".

## 9. Cómo quiero la respuesta

1. Primero, los **principios de diseño** (5 o 6) y la propuesta de identidad neutra.
2. Después, los **tokens**, la **biblioteca de componentes** y las **pantallas**, en ese orden.
3. Empieza las pantallas por las de mayor impacto:
   - catálogo, carrito y checkout en móvil;
   - seguimiento;
   - pedidos y detalle de pedido en el admin;
   - inventario;
   - edición de producto.
4. En cada pantalla anota qué componente de PrimeVue usa (admin) o qué componente propio (público), y los estados que cubre.
5. Señala los **supuestos** que hiciste y las **preguntas abiertas** para el negocio.
