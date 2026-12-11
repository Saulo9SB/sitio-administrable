# 08 — Módulo Estética: servicios, agenda y reservaciones

> **Estado:** borrador para revisión · **Fecha:** 2026-12-11
> **Para qué:** que una estética o salón de belleza con varias sucursales publique sus servicios, reciba reservaciones en línea **sin que el cliente cree cuenta**, cobre con tarjeta, efectivo o transferencia y consulte sus resultados.
> **Dónde vive:** es un **módulo nuevo** de este mismo producto (D-57). Reutiliza empresa, sucursales, usuarios, roles, clientes, tema, Mercado Pago y notificaciones; agrega servicios, precios por sucursal, tiempos, horarios, agenda y reservaciones.
> **Fuera de alcance:** inventario de insumos, nómina, comisiones, contabilidad y CFDI (sigue D-45).

## Índice

1. [Resumen](#1-resumen)
2. [Qué se reutiliza y qué es nuevo](#2-qué-se-reutiliza-y-qué-es-nuevo)
3. [Principios de UX: una pantalla, una tarea](#3-principios-de-ux-una-pantalla-una-tarea)
4. [Mapa de navegación del admin](#4-mapa-de-navegación-del-admin)
5. [Mapa del sitio público](#5-mapa-del-sitio-público)
6. [Catálogos atomizados](#6-catálogos-atomizados)
7. [Cliente final sin login: el teléfono como llave](#7-cliente-final-sin-login-el-teléfono-como-llave)
8. [Procesos atomizados](#8-procesos-atomizados)
9. [Algoritmo de disponibilidad](#9-algoritmo-de-disponibilidad)
10. [Pagos y cobro](#10-pagos-y-cobro)
11. [Estados](#11-estados)
12. [Reglas de negocio](#12-reglas-de-negocio)
13. [Consultas](#13-consultas)
14. [Notificaciones](#14-notificaciones)
15. [Requerimientos funcionales](#15-requerimientos-funcionales)
16. [Requerimientos de UX/UI](#16-requerimientos-de-uxui)
17. [Identidad visual: rosa nude y dorado suave](#17-identidad-visual-rosa-nude-y-dorado-suave)
18. [Modelo de datos](#18-modelo-de-datos)
19. [Funciones de BD y endpoints](#19-funciones-de-bd-y-endpoints)
20. [Permisos](#20-permisos)
21. [Entregas por fase](#21-entregas-por-fase)
22. [Riesgos](#22-riesgos)
23. [Preguntas abiertas](#23-preguntas-abiertas)

---

## 1. Resumen

```mermaid
flowchart LR
    E["🏢 Empresa"] --> S["🏬 Sucursales<br/>horario · comida · días no laborables"]
    S --> U["👩 Especialistas<br/>horario · habilidades"]
    S --> SS["💇 Servicios de la sucursal<br/>precio · duración · limpieza"]
    SS --> A["📅 Agenda<br/>solo huecos donde cabe la duración"]
    A --> R["📝 Reservación<br/>sin login · celular = llave"]
    R --> C["👤 Cliente<br/>se registra o se liga por teléfono"]
    R --> V["🧾 Venta y pagos<br/>tarjeta · efectivo · SPEI"]
```

- **La duración manda en la agenda.** Una cita ocupa la duración del servicio más su limpieza: un corte de 40 min bloquea 45 min; un planchado de 2 h bloquea 2 h 10 min.
- **Todo cuelga de la sucursal:** horario, comida, días no laborables, servicios que ofrece, precio y duración.
- **El cliente nunca inicia sesión.** Solo al reservar (pague en línea o en efectivo) escribe su celular y su nombre; con el celular se registra o se liga en el catálogo de clientes (D-58).
- **Reservación, venta, pago y servicio realizado son cuatro cosas distintas**, cada una con su propio estado (D-63).

---

## 2. Qué se reutiliza y qué es nuevo

| Pieza | Hoy en el repo | En el módulo Estética |
|---|---|---|
| Empresa y sucursales | Doc 04, D-22 a D-24 | Se usan tal cual. La sucursal suma **horario**, **comida**, **días no laborables** y **horarios especiales** |
| Usuarios, roles y filtro por sucursal | D-26, D-28, D-44, D-56 | Se usan tal cual. Nuevos permisos `agenda.*`, `servicios.*`, `horarios.*`. Un usuario puede marcarse como **especialista** |
| Clientes | Doc 05, D-31 a D-35 | El teléfono sigue siendo la llave. **Cambia:** toda reservación registra o liga al cliente, aunque no pida factura (D-58) |
| Tema y marca | D-52, `packages/tema` | Nueva paleta predefinida **Estética** (rosa nude + dorado suave) (D-65) |
| Mercado Pago, SPEI, efectivo | D-14, D-15, D-21 | Se usan para el **anticipo** o el pago total de la reservación |
| Escritura desde el sitio público | D-05, D-13 (solo funciones de BD) | Nuevas funciones `fn_disponibilidad`, `fn_crear_reservacion`, `fn_cancelar_reservacion_cliente` (sección 19) |
| Seguimiento sin login | D-20 (enlace secreto + WhatsApp) | El cliente consulta, reprograma o cancela su cita con un **enlace secreto** (D-59) |
| Productos e inventario | Docs 03 y 06 | No se tocan. Un servicio **no** es un producto (D-60) |

---

## 3. Principios de UX: una pantalla, una tarea

El prototipo anterior mezclaba catálogos y procesos en la misma pantalla. Estas reglas lo evitan (D-64):

1. **Una pantalla = una tarea.** Listar, crear y editar son rutas distintas (`/servicios`, `/servicios/nuevo`, `/servicios/:id`). Nada de catálogos dentro de procesos ni procesos dentro de catálogos.
2. **El menú separa cuatro mundos:** Procesos (lo del día), Catálogos (lo que se configura), Consultas (lo que se mide) y Seguridad (quién entra). Un catálogo nunca aparece dentro de Procesos.
3. **Cada catálogo tiene su propia página** con su propia URL; no hay "pestañas de catálogos" en una sola pantalla.
4. **Listas paginadas del lado del servidor:** 20 filas por página, con número de página en la URL (`?pagina=3`), buscador y filtros que también viven en la URL. Volver atrás regresa a la misma página y filtros.
5. **Formularios en página propia, divididos en secciones cortas** (máx. 6 campos por sección), con guardar fijo abajo en teléfono.
6. **Los procesos largos son asistentes con un paso por ruta** (`/reservar/servicios`, `/reservar/horario`…). Recargar no pierde el avance; el botón Atrás del navegador funciona.
7. **Migas de pan** en escritorio (Catálogos › Servicios › Planchado) y título con botón Atrás en teléfono.
8. **El contexto de sucursal siempre visible** arriba; cambiarlo recarga la página actual con la nueva sucursal.
9. **Lo que se edita a menudo, a un clic:** precio y duración se editan desde la ficha del servicio por sucursal, no desde un catálogo aparte escondido.
10. **Estados con color y texto** (nunca solo color) y los mismos colores en todo el sistema.

---

## 4. Mapa de navegación del admin

El menú lateral (☰ en teléfono) tiene cinco grupos. Cada línea es una página distinta.

| Grupo | Página | Ruta | Qué hace |
|---|---|---|---|
| Inicio | Inicio | `/` | Imagen de bienvenida, resumen del día, próximas citas y pendientes |
| **Procesos** | Agenda del día | `/agenda` | Lista y vista por especialista del día |
| | Agenda semanal | `/agenda/semana` | 7 días con filtro por especialista |
| | Agenda mensual | `/agenda/mes` | Ocupación por día |
| | Detalle de cita | `/citas/:folio` | Estado, llegada, inicio, fin, notas |
| | Cobro de cita | `/citas/:folio/cobro` | Saldo, métodos, cambio, comprobante |
| | Nueva reservación | `/reservaciones/nueva/:paso` | Asistente de 4 pasos (cliente, servicios, horario, pago) |
| | Por confirmar | `/reservaciones/por-confirmar` | Citas de mañana sin confirmar |
| | Transferencias por validar | `/pagos/por-validar` | SPEI con comprobante pendiente |
| | Lista de espera | `/lista-espera` | Clientes esperando un hueco |
| | Corte de caja | `/caja/corte` | Cobrado del día por método |
| **Catálogos** | Clientes | `/catalogos/clientes` | Ya existe (doc 05); suma historial de citas y paquetes |
| | Categorías de servicio | `/catalogos/categorias-servicio` | |
| | Servicios | `/catalogos/servicios` | Lista; ficha con fotos, variantes y requisitos |
| | Servicios por sucursal | `/catalogos/servicios/:id/sucursales` | Precio y duración por sucursal y variante |
| | Listas de precios | `/catalogos/listas-precios` | Vigencias y listas de temporada |
| | Paquetes | `/catalogos/paquetes` | Combos y bonos de sesiones |
| | Promociones | `/catalogos/promociones` | Por servicio, por día y horario, cupones |
| | Horario de sucursal | `/catalogos/sucursales/:id/horario` | Semana, comida, último inicio, reserva en línea |
| | Días no laborables | `/catalogos/dias-no-laborables` | Festivos y cierres, en calendario anual |
| | Horarios especiales | `/catalogos/horarios-especiales` | Temporadas |
| | Cabinas y estaciones | `/catalogos/sucursales/:id/estaciones` | Recursos que no se pueden empalmar |
| | Especialistas | `/catalogos/especialistas` | Horario, habilidades y ausencias de cada uno |
| | Motivos de cancelación | `/catalogos/motivos-cancelacion` | |
| | Políticas de reservación | `/catalogos/politicas` | Anticipo, cancelación, tolerancia |
| | Plantillas de mensajes | `/catalogos/plantillas` | WhatsApp y correo |
| | Empresa, sucursales | Ya existen | Sin cambios |
| **Consultas** | Servicios más vendidos | `/consultas/servicios` | |
| | Mejores horarios | `/consultas/horarios` | Mapa de calor día × hora |
| | Ventas por mes | `/consultas/meses` | Comparado con el año anterior |
| | Cancelaciones e inasistencias | `/consultas/cancelaciones` | |
| | Ocupación | `/consultas/ocupacion` | Por especialista y sucursal |
| **Seguridad** | Usuarios, roles, mi cuenta | Ya existen | Suma los permisos de la sección 20 |

---

## 5. Mapa del sitio público

El cliente navega sin cuenta. El asistente de reserva tiene un paso por ruta.

| Página | Ruta | Contenido |
|---|---|---|
| Inicio | `/` | Ya existe (Home administrable); suma botón **Reservar** y bloque de servicios destacados |
| Servicios | `/servicios` | Categorías y servicios con precio "desde" y duración |
| Categoría | `/servicios/:categoria` | Servicios de la categoría, paginados |
| Detalle | `/servicios/:categoria/:servicio` | Fotos, descripción, variantes con precio y duración, requisitos, **Reservar este servicio** |
| Paquetes y promociones | `/promociones` | Paquetes y promociones vigentes |
| Reservar · 1 Sucursal | `/reservar/sucursal` | Se salta si hay una sola sucursal activa (D-27) |
| Reservar · 2 Servicios | `/reservar/servicios` | Elegir uno o varios, con variante |
| Reservar · 3 Especialista y horario | `/reservar/horario` | "Sin preferencia" o especialista; 14 días; horarios en Mañana, Tarde, Noche |
| Reservar · 4 Tus datos | `/reservar/datos` | Celular y nombre (correo opcional); aceptar política y aviso de privacidad |
| Reservar · 5 Pago | `/reservar/pago` | Tarjeta (total o anticipo), SPEI o pagar en sucursal |
| Confirmación | `/reservar/confirmada/:token` | Folio, resumen, agregar a calendario, WhatsApp |
| Mi cita | `/cita/:token` | Ver, reprogramar o cancelar con el enlace secreto (D-59) |
| Sucursales | `/sucursales` | Dirección, horario de hoy, avisos de cierre |

---

## 6. Catálogos atomizados

Todos los catálogos comparten: **activo**, **creado/modificado por** y **fechas** (como el resto del repo); se desactivan, no se borran, si ya tienen movimientos.

### 6.1 Horario de sucursal

Una fila por sucursal y día de la semana.

| Campo | Tipo | Obligatorio | Regla | Ejemplo |
|---|---|---|---|---|
| Sucursal | lista | Sí | | Centro |
| Día | 1–7 | Sí | Único por sucursal y vigencia | Lunes |
| Abre | sí/no | Sí | No = cerrado ese día | Sí |
| Hora de apertura | hora | Si abre | < cierre | 10:00 |
| Hora de cierre | hora | Si abre | Ningún servicio termina después | 20:00 |
| Último inicio | hora | No | Ningún servicio empieza después | 19:00 |
| Comida inicio / fin | hora | No | Dentro del horario | 14:00–15:00 |
| Cierra en comida | sí/no | Sí | No = sigue abierta con comidas escalonadas | No |
| Reserva en línea desde / hasta | hora | No | Dentro del horario; la web puede ofrecer menos | 10:00–18:30 |
| Vigencia desde / hasta | fecha | Desde sí | Permite programar un cambio de horario | 01/01/2027 |

Pantalla: tabla de 7 días con interruptor Abre; botones **Copiar a otros días** y **Copiar a otras sucursales**.

### 6.2 Días no laborables

| Campo | Tipo | Obligatorio | Regla |
|---|---|---|---|
| Fecha o rango | fecha | Sí | |
| Alcance | Empresa / sucursal | Sí | |
| Tipo | Festivo oficial / Festivo de la empresa / Cierre extraordinario / Vacaciones | Sí | Los festivos oficiales se cargan por año con semilla |
| Cierre | Todo el día / Horario reducido | Sí | Reducido pide apertura y cierre |
| Motivo para el cliente | texto (120) | No | Se muestra en la web |

Si ya hay citas ese día, **no se guarda** hasta reprogramarlas o confirmar el aviso a cada cliente (RN-E14). Pantalla: calendario anual + lista.

### 6.3 Horarios especiales

Nombre, rango de fechas, días de la semana, apertura, cierre, comida y sucursales. Sustituyen al horario semanal sin borrarlo (temporada navideña, San Valentín, Día de las Madres).

### 6.4 Cabinas y estaciones

Sucursal, nombre (Cabina facial, Sillón 1, Mesa de uñas 2), tipo y servicios que admite. Capacidad 1: dos citas no pueden usar la misma cabina al mismo tiempo aunque haya dos especialistas libres.

### 6.5 Categorías de servicio

Nombre, slug, descripción corta, imagen, orden, mostrar en el menú. Semilla: Cortes de cabello, Tintes y coloración, Tratamientos capilares, Peinados, Manicure, Pedicure, Maquillaje, Tratamientos faciales, Depilación, Cejas y pestañas, Novias y eventos.

### 6.6 Servicios

| Campo | Tipo | Obligatorio | Regla | Ejemplo |
|---|---|---|---|---|
| Clave | automática | Sí | `S-000123` | S-000017 |
| Categoría principal | lista | Sí | | Tratamientos capilares |
| Nombre | texto (100) | Sí | Único normalizado (D-55) | Planchado / keratina |
| Descripción corta | texto (140) | Sí | Qué se hace + resultado + para quién | Alaciado con keratina que elimina el frizz y deja el cabello liso hasta por 3 meses. Ideal para cabello grueso. |
| Descripción completa | texto (600) | No | | |
| Público | Mujer / Hombre / Niñas y niños / Todos | Sí | | Todos |
| Requiere valoración | sí/no | Sí | Sí = en la web solo se reserva la valoración | No |
| Reservable en línea | sí/no | Sí | No = solo en mostrador | Sí |
| Estado | Borrador / Publicado / Inactivo | Sí | Publicado exige foto, precio y duración en al menos una sucursal (como D-37) | Publicado |

### 6.7 Fotos de servicio

Hasta 6 por servicio, una principal; texto alternativo obligatorio; se suben a R2 con el flujo de imágenes existente (D-07).

### 6.8 Variantes de servicio

Nombre y orden (Cabello corto, medio, largo; Uñas cortas, largas). Un servicio sin variantes tiene una variante "Única" implícita. Cambian precio y duración sin duplicar el servicio (D-61).

### 6.9 Servicios por sucursal

Sucursal, servicio, activo, visible en web y estación requerida. Un servicio solo aparece en la web de la sucursal que lo tiene activo con precio y duración vigentes.

### 6.10 Listas de precios

**Encabezado:** sucursal, nombre, tipo (General / Temporada), vigencia, IVA incluido, estado (Borrador / Vigente / Vencida). Una lista General vigente por sucursal; una de Temporada se sobrepone mientras dure. El precio es por sucursal (D-66).
**Detalle:** lista, servicio, variante, precio y "precio desde" (para los que requieren valoración). El precio de una cita **se congela** al reservar (RN-E10).

### 6.11 Tiempos (duraciones)

| Campo | Tipo | Obligatorio | Ejemplo |
|---|---|---|---|
| Servicio y variante | lista | Sí | Planchado · Cabello largo |
| Sucursal | lista | No (vacío = todas) | |
| Duración | minutos, múltiplo de 5 | Sí | 120 |
| Preparación antes | minutos | No | 0 |
| Limpieza después | minutos | No | 10 |
| **Bloquea en agenda** | calculado | — | 130 |

| Servicio | Variante | Duración | Limpieza | Bloquea |
|---|---|---|---|---|
| Corte de dama | Cabello medio | 40 min | 5 min | 45 min |
| Planchado / keratina | Cabello largo | 120 min | 10 min | 130 min |
| Manicure gel | Uñas cortas | 60 min | 10 min | 70 min |
| Facial profundo | Única | 75 min | 15 min | 90 min |

### 6.12 Requisitos y restricciones

Servicio, tipo (Antes de la cita / Contraindicación / Después de la cita), texto y "el cliente debe aceptarlo". Ejemplo: prueba de alergia 48 h antes de un tinte.

### 6.13 Especialistas

No es un catálogo nuevo de personas: es un **perfil sobre el usuario** existente (D-62).

| Sección | Campos |
|---|---|
| Perfil | Usuario, nombre público, foto, biografía corta, visible en la web |
| Horario | Por día: entrada, salida, comida; siempre dentro del horario de la sucursal |
| Habilidades | Servicios que realiza; duración propia opcional |
| Ausencias y bloqueos | Rango, motivo (vacaciones, incapacidad, capacitación, personal); no se guarda si choca con citas sin reasignar |

### 6.14 Paquetes

Nombre, tipo (Combo de servicios / Bono de N sesiones), servicios y cantidades, precio, vigencia en días desde la compra, sucursales donde se consume.

### 6.15 Promociones

Nombre, tipo (porcentaje, monto, precio especial), aplica a (servicio, categoría, paquete, primera visita), **días de la semana y rango de horas**, vigencia, sucursales, cupón opcional, usos totales y por cliente, cupo de citas con promoción por día.

### 6.16 Motivos de cancelación

Descripción, quién lo usa (cliente / estética) y si genera cargo.

### 6.17 Políticas de reservación

Por empresa con excepción por sucursal: anticipo (% o monto), servicios que lo exigen, minutos para pagar antes de liberar, horas mínimas para cancelar sin cargo, tolerancia de retraso, inasistencias que obligan anticipo, días máximos hacia adelante, horas mínimas de anticipación, reprogramaciones permitidas desde la web.

### 6.18 Plantillas de mensajes

Evento, canal (WhatsApp / correo), texto con variables `{cliente}`, `{servicio}`, `{fecha}`, `{hora}`, `{sucursal}`, `{enlace}`.

---

## 7. Cliente final sin login: el teléfono como llave

El cliente **nunca crea cuenta ni contraseña**. Solo cuando confirma una reservación (con pago en línea o en efectivo) escribe sus datos, y el sistema lo registra o lo liga al catálogo de clientes usando el celular (D-58).

```mermaid
flowchart TD
    A["Cliente escribe celular y nombre<br/>en Reservar · Tus datos"] --> B{"¿El celular normalizado<br/>ya existe?"}
    B -- No --> C["Se crea el cliente<br/>nombre + celular + correo opcional<br/>origen: web · sin datos fiscales"]
    B -- Sí --> D["Se liga la reservación al cliente existente<br/>sin modificar sus datos"]
    D --> E{"¿El nombre escrito<br/>difiere del guardado?"}
    E -- Sí --> F["La reservación guarda el nombre escrito<br/>y se marca 'revisar nombre' en el admin"]
    E -- No --> G["Listo"]
    C --> G
    F --> G
```

Reglas:

1. **Normalización:** se quitan espacios, guiones, paréntesis y `+52`; deben quedar 10 dígitos (como doc 05).
2. **Datos mínimos:** celular y nombre obligatorios; correo opcional; nada más.
3. **El sitio nunca muestra datos de un cliente.** Si el celular ya existe no se autocompleta el nombre ni se dice "ya estás registrada": se acepta lo que escribe y se resuelve en el admin (protege la privacidad y evita adivinar teléfonos).
4. **Un celular = un cliente** (respeta D-35). Si el celular es un contacto de otro cliente, la reservación se liga a ese cliente.
5. **Datos fiscales siguen siendo opcionales** y solo se piden si quiere factura (D-34 se conserva para la factura).
6. **Consentimiento:** casilla obligatoria de aviso de privacidad; casilla separada y opcional para recibir promociones por WhatsApp.
7. **Ver o cambiar su cita** sin login: con el enlace secreto que llega por WhatsApp y correo (D-59). El enlace caduca 7 días después de la cita.
8. **Anti-abuso:** Turnstile en el paso de datos (como la tienda), máximo 3 reservaciones activas por celular y una por horario.

---

## 8. Procesos atomizados

Cada proceso es una página o un asistente con un paso por ruta.

### P1. Reservar en línea (cliente)

| Paso | Página | Valida | Excepción |
|---|---|---|---|
| 1 | Sucursal | Sucursal activa | Se salta si solo hay una |
| 2 | Servicios | Servicio publicado, reservable en línea, con precio y duración en la sucursal | Si requiere valoración, se cambia por la cita de valoración |
| 3 | Especialista y horario | Hueco libre con el algoritmo (sección 9); se **aparta 10 min** | Si el hueco se ocupó: aviso + 3 horarios cercanos |
| 4 | Tus datos | Celular de 10 dígitos, nombre, privacidad aceptada, Turnstile | Más de 3 citas activas: se pide llamar a la sucursal |
| 5 | Pago | Política de anticipo de la sucursal y del cliente | Tarjeta rechazada: reintentar; el apartado se extiende 5 min |
| — | Confirmación | Reservación creada; cliente registrado o ligado | Pago aprobado tras cerrar el navegador: llega por webhook |

### P2. Nueva reservación en sucursal o por teléfono (personal)

Cliente (buscar por celular o alta rápida de 2 campos) → Servicios → Horario (puede forzar con permiso `agenda.forzar` y motivo) → Pago (al llegar, anticipo ahora o enlace de pago).

### P3. Confirmación de citas

Un día antes sale el recordatorio con enlace. Las que no respondan aparecen en **Por confirmar** para llamar o escribir. Una cita pagada al 100 % cuenta como confirmada.

### P4. Recepción y atención (página de detalle de cita)

**Llegó** (hora real) → **Iniciar** → **Finalizar** (notas técnicas, fotos de antes y después con permiso del cliente). Servicios agregados en el momento se suman a la venta; el sistema avisa si chocan con la siguiente cita.

### P5. Cobro (página propia)

Muestra total, anticipo, descuentos y saldo. Métodos: efectivo (recibido y cambio), terminal (referencia), SPEI, enlace, sesión de paquete. Liquidar genera folio y comprobante por WhatsApp y correo.

### P6. Reprogramar

Nuevo horario con el algoritmo; anticipo y precio congelado se trasladan; cuenta de reprogramaciones.

### P7. Cancelar y no asistió

Motivo del catálogo; la política decide reembolso, saldo a favor o pérdida del anticipo; libera el horario y avisa a la lista de espera. **No asistió** se marca pasada la tolerancia y suma al contador del cliente.

### P8. Venta y consumo de paquetes

Se vende como cualquier venta; al pagarse nace el paquete del cliente. Reservar con paquete **aparta** la sesión; se **consume** al marcar Atendida; vuelve si se cancela a tiempo.

### P9. Lista de espera

Fecha, servicio y rango de horas. Al liberarse un hueco compatible se avisa a los 3 primeros; el primero que confirme se lo queda; la oferta vence a los 30 min.

### P10. Corte de caja

Por sucursal y día: total por método, anticipos, saldos pendientes, reembolsos y diferencia contra el efectivo contado. No es contabilidad.

---

## 9. Algoritmo de disponibilidad

Entrada: sucursal, fecha, servicios con variante, especialista opcional. Lo calcula `fn_disponibilidad` en la BD para que la web y el admin vean lo mismo (D-67).

1. **Duración total** = suma de los bloques de cada servicio (duración + limpieza) + preparación del primero.
2. Día no laborable de la sucursal → sin horarios. Horario especial vigente → reemplaza al semanal.
3. Ventana base = apertura → cierre, menos la comida si la sucursal cierra.
4. Candidatos = especialistas de la sucursal con habilidad en todos los servicios elegidos, sin ausencia ese día (o solo el elegido).
5. Por candidato: ventana base ∩ su horario − su comida − bloqueos − citas activas (Retenida no vencida, Pendiente de pago, Confirmada, En sala, En servicio) con su limpieza.
6. Recorrer en pasos del intervalo de la sucursal (15 min): un inicio vale si `inicio + duración total ≤ fin de la ventana`, `inicio ≤ último inicio`, y la estación requerida está libre.
7. Quitar inicios antes de `ahora + anticipación mínima` y, para la web, fuera de "reserva en línea desde/hasta".
8. Unir candidatos. Con "Sin preferencia" se asigna a quien tenga menos minutos ocupados ese día.
9. Marcar los horarios con promoción vigente y devolverlos agrupados en Mañana, Tarde y Noche.

**Ejemplo:** sucursal 10:00–20:00, especialista libre 10:00–14:00 y 15:00–20:00. Planchado (130 min): de 10:00 a 11:50 y de 15:00 a 17:50. Corte (45 min): de 10:00 a 13:15 y de 15:00 a 19:00 si el último inicio es 19:00.

**Prevención de empalmes:** apartado de 10 min (estado Retenida) + restricción de exclusión en PostgreSQL sobre `(especialista_id, tstzrange)` y `(estacion_id, tstzrange)` para citas activas (RN-E01). Dos personas que confirman el mismo hueco al mismo tiempo: una entra, la otra recibe 3 alternativas.

---

## 10. Pagos y cobro

| Método | Cuándo | Quién lo registra | Efecto en la cita |
|---|---|---|---|
| Tarjeta en línea, total | Al reservar | Webhook de Mercado Pago (D-15) | Confirmada y pagada |
| Tarjeta en línea, anticipo | Al reservar; obligatorio según política | Webhook | Confirmada con anticipo |
| Pagar en sucursal (efectivo o terminal) | Al llegar | Recepción | Confirmada; pago pendiente |
| Anticipo en efectivo | En persona | Recepción | Confirmada con anticipo |
| SPEI | Antes de la cita, con comprobante | Recepción valida | Pendiente de pago hasta validar |
| Enlace de pago | Reservas por teléfono o WhatsApp | Webhook | Igual que tarjeta; el enlace vence con el apartado |
| Mixto | Anticipo con tarjeta + resto en efectivo | Webhook + recepción | Pagada cuando la suma cubre el total |
| Sesión de paquete | Cliente con paquete vigente | Sistema | Cubierta por paquete |

- El pago con tarjeta solo se da por bueno con el webhook validado e idempotente (reusa API-053 y similares).
- Ningún precio ni total se toma del navegador (CONTRIBUTING).
- No se guardan datos de tarjeta.
- Pago aprobado después de vencer el apartado y con el horario ya ocupado → se ofrece otro horario o se reembolsa.

---

## 11. Estados

### Reservación (encabezado de la visita)

```mermaid
stateDiagram-v2
    [*] --> Retenida: elige horario
    Retenida --> PendientePago: datos capturados y requiere anticipo
    Retenida --> Confirmada: pago en sucursal permitido
    Retenida --> Expirada: pasan 10 min
    PendientePago --> Confirmada: pago aprobado
    PendientePago --> Expirada: vence el plazo
    Confirmada --> EnSala: llegó
    Confirmada --> Cancelada
    Confirmada --> NoAsistio: pasa la tolerancia
    EnSala --> EnServicio: inicia
    EnServicio --> Atendida: finaliza
    Atendida --> [*]
    Cancelada --> [*]
    NoAsistio --> [*]
    Expirada --> [*]
```

### Otros estados

| Objeto | Estados |
|---|---|
| Cita (cada servicio dentro de la reservación) | Programada → En proceso → Realizada · No realizada (con motivo) |
| Venta | Abierta · Con anticipo · Pagada · Con saldo a favor · Reembolsada parcial/total · Anulada |
| Pago | Iniciado · Pendiente de validar · Aprobado · Rechazado · Expirado · Reembolsado parcial/total · Anulado |
| Paquete del cliente | Pendiente de pago · Activo · Por vencer · Agotado · Vencido · Cancelado |
| Sesión de paquete | Disponible → Apartada → Consumida (o regresa a Disponible) |
| Oferta de lista de espera | Enviada · Aceptada · Vencida |

---

## 12. Reglas de negocio

| ID | Regla |
|---|---|
| RN-E01 | Un especialista o una estación no pueden tener dos citas activas que se traslapen (restricción de exclusión en la BD) |
| RN-E02 | Una cita ocupa duración + limpieza; nunca termina después del cierre ni empieza después del último inicio |
| RN-E03 | El apartado (Retenida) dura 10 min; con anticipo obligatorio, la reservación se libera si no se paga en 10 min en línea o en 2 h con enlace de pago |
| RN-E04 | Tolerancia de retraso 15 min; después se marca No asistió, se pierde el anticipo y suma 1 al contador |
| RN-E05 | Con 2 inasistencias en 6 meses el anticipo con tarjeta se vuelve obligatorio para ese cliente |
| RN-E06 | Cancelar con 24 h o más: reembolso total o saldo a favor; con menos: el anticipo no se devuelve salvo autorización del gerente |
| RN-E07 | Cambio de especialista permitido si el nuevo tiene la habilidad y el hueco; el precio no cambia |
| RN-E08 | Si un servicio se alarga y choca con la siguiente cita, recepción recibe aviso para mover o reasignar; la duración real se guarda |
| RN-E09 | Un paquete vencido pierde sus sesiones; el gerente puede extenderlo una vez con motivo |
| RN-E10 | El precio y el descuento de la cita se congelan al reservar; cambiar la lista no afecta citas existentes |
| RN-E11 | Un servicio con valoración no se reserva directo en la web: se reserva la valoración |
| RN-E12 | Máximo 2 reprogramaciones por cita desde la web; más, solo por recepción |
| RN-E13 | Mínimo 2 h de anticipación; máximo 60 días hacia adelante (configurable) |
| RN-E14 | No se guarda un día no laborable ni una ausencia que choque con citas sin reasignar o sin aviso |
| RN-E15 | Toda reservación queda ligada a un cliente identificado por celular (D-58) |
| RN-E16 | Un celular no puede tener más de 3 reservaciones activas ni dos en el mismo horario |
| RN-E17 | Un servicio desactivado conserva sus citas futuras pero deja de mostrarse |
| RN-E18 | Una promoción por horario respeta su cupo diario; al agotarse, esos horarios dejan de mostrar la etiqueta |

---

## 13. Consultas

Barra de filtros común (periodo, sucursal, categoría, servicio, especialista, origen, método de pago), filtros en la URL y exportar a Excel. Cuentan citas **Atendidas** y ventas **Pagadas**.

| ID | Consulta | Qué responde | Gráfica | Fase |
|---|---|---|---|---|
| C1 | Servicios más vendidos | Ranking por cantidad e ingreso | Barras horizontales | 1 |
| C2 | Mejores horarios | Citas por día × hora | Mapa de calor | 1 |
| C3 | Ventas por mes | Ingreso y citas por mes contra el año anterior | Líneas | 1 |
| C4 | Ventas por sucursal | Ingreso, citas, ticket promedio | Barras | 1 |
| C5 | Cancelaciones e inasistencias | Cantidad, tasa y motivo | Barras | 1 |
| C6 | Ingresos por método de pago | Efectivo, tarjeta, SPEI, paquetes | Barras apiladas | 1 |
| C7 | Ocupación | Minutos reservados ÷ disponibles | Barras | 2 |
| C8 | Clientes | Nuevas contra recurrentes; sin volver en 90 días | Tabla | 2 |

---

## 14. Notificaciones

| Evento | Cliente | Personal | Canal | Fase |
|---|---|---|---|---|
| Reservación confirmada (con enlace secreto) | Sí | Recepción y especialista | WhatsApp + correo / aviso en el admin | 1 |
| Recordatorio 24 h | Sí, con confirmar / reprogramar / cancelar | — | WhatsApp | 1 |
| Cambio de horario o cancelación | Sí | Especialista | WhatsApp + correo / aviso | 1 |
| Pago confirmado | Sí, con folio | — | Correo | 1 |
| Enlace de pago por vencer | Sí | — | WhatsApp | 1 |
| Transferencia por validar | — | Recepción | Aviso en el admin | 1 |
| Lugar disponible (lista de espera) | Sí | — | WhatsApp | 2 |
| Paquete por vencer (15 y 3 días) | Sí | — | WhatsApp | 2 |
| Encuesta y "vuelve a reservar" | Sí | — | WhatsApp | 3 |

Sin mensajes entre 21:00 y 8:00. Mientras no exista la API oficial de WhatsApp, el sistema genera el mensaje y un botón **Enviar por WhatsApp** (como D-20).

---

## 15. Requerimientos funcionales

| ID | Requerimiento | Actor | Fase |
|---|---|---|---|
| RF-E01 | Capturar horario semanal, comida, último inicio y horario en línea por sucursal | Gerente | 1 |
| RF-E02 | Capturar días no laborables y horarios especiales, con calendario anual | Gerente | 1 |
| RF-E03 | Capturar categorías y servicios con fotos, descripción corta y variantes | Administrador | 1 |
| RF-E04 | Activar servicios por sucursal con precio, duración y limpieza por variante | Gerente | 1 |
| RF-E05 | Listas de precios con vigencia y temporada | Gerente | 1 |
| RF-E06 | Perfil de especialista con horario, habilidades y ausencias | Gerente | 1 |
| RF-E07 | Cabinas y estaciones por sucursal | Gerente | 2 |
| RF-E08 | Calcular disponibilidad real con el algoritmo de la sección 9 | Sistema | 1 |
| RF-E09 | Reservar en línea en 5 pasos sin cuenta | Cliente | 1 |
| RF-E10 | Registrar o ligar al cliente por celular al confirmar la reservación | Sistema | 1 |
| RF-E11 | Ver, reprogramar y cancelar la cita con enlace secreto | Cliente | 1 |
| RF-E12 | Reservar desde el admin con alta rápida de cliente | Recepción | 1 |
| RF-E13 | Agenda diaria (lista y por especialista), semanal y mensual | Personal | 1 |
| RF-E14 | Marcar llegada, inicio y fin; notas técnicas | Recepción, especialista | 1 |
| RF-E15 | Cobrar con efectivo, terminal, SPEI, tarjeta o mixto; comprobante | Recepción | 1 |
| RF-E16 | Anticipo con Mercado Pago según política | Cliente | 1 |
| RF-E17 | Cancelar con motivo y aplicar política | Cliente, recepción | 1 |
| RF-E18 | Marcar inasistencias y exigir anticipo por historial | Sistema | 1 |
| RF-E19 | Consultas C1 a C6 con filtros y exportación | Gerente, dueño | 1 |
| RF-E20 | Confirmación y recordatorio con enlace | Sistema | 1 |
| RF-E21 | Paquetes por sesiones con apartado y consumo | Recepción, cliente | 2 |
| RF-E22 | Promociones por servicio y por día y horario, con cupo | Administrador | 2 |
| RF-E23 | Lista de espera con oferta automática | Cliente, recepción | 2 |
| RF-E24 | Corte de caja diario | Gerente | 2 |
| RF-E25 | Membresías, tarjetas de regalo, encuestas, campañas | — | 3 |

---

## 16. Requerimientos de UX/UI

| ID | Requerimiento | Prioridad |
|---|---|---|
| UX-E01 | Una pantalla = una tarea; listar, crear y editar en rutas distintas | Alta |
| UX-E02 | Menú en cinco grupos: Inicio, Procesos, Catálogos, Consultas, Seguridad; ningún catálogo dentro de Procesos | Alta |
| UX-E03 | Cada catálogo en su propia página y URL | Alta |
| UX-E04 | Listas paginadas en servidor (20 por página) con página, búsqueda y filtros en la URL | Alta |
| UX-E05 | Formularios por secciones de máx. 6 campos; guardar fijo abajo en teléfono | Alta |
| UX-E06 | Asistentes con un paso por ruta; Atrás del navegador funciona; no se pierde el avance al recargar | Alta |
| UX-E07 | Migas de pan en escritorio; título con Atrás en teléfono | Media |
| UX-E08 | Sucursal actual visible siempre; cambiarla recarga la página con la nueva sucursal | Alta |
| UX-E09 | Inicio con imagen de bienvenida configurable, resumen del día y próximas citas | Alta |
| UX-E10 | Agenda con bloques del alto de su duración y estado + pago visibles | Alta |
| UX-E11 | Estados con color y texto, iguales en todo el sistema | Alta |
| UX-E12 | Reserva pública sin cuenta: celular y nombre, nada más obligatorio | Alta |
| UX-E13 | Horarios agrupados en Mañana, Tarde y Noche; días sin lugar en gris con motivo | Alta |
| UX-E14 | Resumen fijo con total y duración durante la reserva | Alta |
| UX-E15 | Acciones destructivas con confirmación y motivo | Alta |
| UX-E16 | Usable desde 360 px; zonas táctiles de 44 × 44 px; contraste AA | Alta |
| UX-E17 | Precios en `$1,250.00 MXN` y horas de 12 h con a. m./p. m. | Alta |
| UX-E18 | Estados vacíos con instrucción y botón; esqueletos al cargar | Media |

---

## 17. Identidad visual: rosa nude y dorado suave

Nueva paleta predefinida **Estética** en `packages/tema/src/paletas.ts` (D-65). El generador de D-52 crea la escala 50–950 y asegura contraste AA.

| Uso | Color | Contraste medido |
|---|---|---|
| Marca (botones, enlaces, activo) | `#8e4f5a` rosa nude profundo | Texto blanco encima: 6.15:1 |
| Acento (detalles, estrellas, separadores) | `#c9a45c` dorado suave | Texto `#3b2a2e` encima: 5.75:1 |
| Fondo de página (escala 50 de la marca) | `#fbf5f2` crema rosado | Texto `#3b2a2e`: 12.49:1 |
| Superficie suave (escala 100–200) | `#e8cfcb` rosa nude | Texto `#3b2a2e`: 9.13:1 |
| Fondo de acento suave | `#fbf3e2` | Texto dorado oscuro `#7a5b1e`: 5.69:1 |

- **Tipografía:** títulos en una serif elegante (Cormorant Garamond o Playfair Display); texto en DM Sans o Nunito Sans. Ambas de Google Fonts.
- **Forma:** esquinas de 14–20 px, sombras muy suaves, mucho espacio en blanco; fotos reales del salón en vez de imágenes de banco.
- **Tono de los textos:** cercano y en femenino cuando se dirige a la clienta ("Bienvenida", "Tu cita"), sin excluir a los clientes hombres en servicios de caballero.

---

## 18. Modelo de datos

Tablas nuevas (código en inglés, `snake_case`; los nombres de negocio en español van en comentarios y en el diccionario de datos). Todas llevan `id`, `created_at`, `created_by`, `updated_at`, `updated_by`, `is_active` como el resto del repo.

| Tabla | Columnas principales | Relaciones |
|---|---|---|
| `branch_schedule` | branch_id, weekday, opens, open_time, close_time, last_start_time, lunch_start, lunch_end, closes_for_lunch, online_from, online_to, valid_from, valid_to | N:1 branch |
| `non_working_day` | branch_id (nulo = empresa), date_from, date_to, kind, full_day, open_time, close_time, public_reason | |
| `special_schedule` | name, date_from, date_to, weekdays, open_time, close_time, lunch_start, lunch_end | N:M branch |
| `station` | branch_id, name, kind | N:M service |
| `service_category` | name, slug, short_description, image_key, sort_order, show_in_menu | 1:N service |
| `service` | code, category_id, name, name_normalized, short_description, long_description, audience, requires_assessment, bookable_online, status | 1:N service_photo, service_variant, service_requirement |
| `service_photo` | service_id, image_key, alt_text, sort_order, is_main | |
| `service_variant` | service_id, name, sort_order | |
| `branch_service` | branch_id, service_id, visible_online, station_kind | único (branch, service) |
| `price_list` | branch_id, name, kind, valid_from, valid_to, tax_included, status | 1:N price_list_item |
| `price_list_item` | price_list_id, service_id, variant_id, price, is_from_price | único (lista, servicio, variante) |
| `service_duration` | service_id, variant_id, branch_id (nulo = todas), duration_min, prep_min, cleanup_min | |
| `service_requirement` | service_id, kind, text, must_accept | |
| `specialist` | user_id, public_name, photo_key, bio, visible_online | 1:1 user |
| `specialist_schedule` | specialist_id, branch_id, weekday, start_time, end_time, lunch_start, lunch_end, valid_from, valid_to | |
| `specialist_skill` | specialist_id, service_id, own_duration_min | |
| `specialist_absence` | specialist_id, starts_at, ends_at, reason | |
| `agenda_block` | branch_id, specialist_id o station_id, starts_at, ends_at, reason | |
| `booking_policy` | branch_id (nulo = empresa), deposit_kind, deposit_value, pay_window_min, free_cancel_hours, late_tolerance_min, no_show_limit, max_days_ahead, min_hours_ahead, max_web_reschedules | |
| `cancellation_reason` | text, used_by, has_charge | |
| `reservation` | folio, public_token_hash, branch_id, customer_id, customer_name_given, phone, email, origin, status, held_until, reschedule_count, cancellation_reason_id, needs_name_review | N:1 customer (doc 05) |
| `appointment` | reservation_id, service_id, variant_id, specialist_id, station_id, starts_at, ends_at (incluye limpieza), price_frozen, discount_frozen, service_status, checked_in_at, started_at, finished_at, notes | **EXCLUDE** `(specialist_id WITH =, tstzrange(starts_at, ends_at) WITH &&)` y lo mismo por `station_id`, solo para estados activos |
| `service_sale` | reservation_id, subtotal, discount, total, paid, balance, status | 1:N service_payment |
| `service_payment` | sale_id, method, amount, status, gateway_ref, received_amount, change_amount, collected_by | idempotencia por gateway_ref |
| `package` / `package_item` | nombre, tipo, precio, vigencia / servicio, cantidad | |
| `customer_package` / `package_session` | customer_id, package_id, sale_id, expires_at, status / service_id, appointment_id, status | |
| `promotion` | kind, value, applies_to, weekdays, time_from, time_to, valid_from, valid_to, coupon_code, max_uses, max_per_customer, daily_quota | N:M service, branch |
| `waitlist_entry` / `waitlist_offer` | customer_id, branch_id, service_id, date, time_from, time_to / appointment slot, sent_at, expires_at, status | |
| `message_template` | event, channel, body, is_active | |

`customer` (doc 05) suma: `origin` (admin, web, mostrador), `no_show_count`, `accepts_marketing` y `privacy_accepted_at`. Sus datos fiscales siguen siendo opcionales.

---

## 19. Funciones de BD y endpoints

### Sitio público (solo funciones, como D-13)

| Función | Qué hace |
|---|---|
| `fn_disponibilidad(branch, date, services[], specialist?)` | Devuelve horarios libres con etiqueta de promoción (sección 9) |
| `fn_apartar_horario(...)` | Crea la reservación Retenida 10 min y devuelve un token temporal |
| `fn_crear_reservacion(token, phone, name, email, consents, payment_choice)` | Valida, registra o liga al cliente por celular (sección 7), congela precios y pasa a Confirmada o Pendiente de pago |
| `fn_registrar_pago_reservacion(gateway_ref, ...)` | Lo llama el webhook de Mercado Pago; idempotente |
| `fn_reprogramar_reservacion_cliente(token, ...)` / `fn_cancelar_reservacion_cliente(token, reason)` | Con el enlace secreto; aplican la política |
| `fn_expirar_reservaciones()` | Cron: vence apartados y pagos no hechos |

### Admin (ASP.NET, rutas bajo `/api/admin`)

`/agenda` (día, semana, mes) · `/reservaciones` (CRUD, reprogramar, cancelar) · `/citas/{id}/llegada|inicio|fin` · `/citas/{id}/cobros` · `/pagos/por-validar` · `/catalogos/servicios` y subrecursos (`fotos`, `variantes`, `sucursales`, `requisitos`) · `/catalogos/listas-precios` · `/catalogos/tiempos` · `/sucursales/{id}/horario` · `/dias-no-laborables` · `/horarios-especiales` · `/especialistas` (horario, habilidades, ausencias) · `/paquetes` · `/promociones` · `/politicas` · `/consultas/*`. Todas paginadas con `?pagina=&tamano=` y filtradas por sucursal (D-26).

---

## 20. Permisos

Se suman a la matriz (DOC-003). El Administrador tiene todos.

| Permiso | Encargado | Recepción | Especialista |
|---|---|---|---|
| `agenda.ver` | ✓ | ✓ | Solo la suya |
| `agenda.editar` (crear, mover, cancelar) | ✓ | ✓ | |
| `agenda.forzar` (fuera de disponibilidad) | ✓ | | |
| `citas.atender` (llegada, inicio, fin, notas) | ✓ | ✓ | ✓ |
| `cobros.registrar` | ✓ | ✓ | |
| `cobros.anular` / `reembolsos.crear` | ✓ | | |
| `servicios.ver` / `servicios.editar` | ✓ / ✓ | ✓ / | ✓ / |
| `precios.editar` / `tiempos.editar` | ✓ | | |
| `horarios.editar` (sucursal, festivos, especiales) | ✓ | | |
| `especialistas.editar` | ✓ | | |
| `promociones.editar` / `paquetes.editar` | ✓ | | |
| `consultas.ver` / `consultas.exportar` | ✓ | | |

Los roles nuevos **Recepción** y **Especialista** se crean como roles administrables (D-28); no son roles de sistema.

---

## 21. Entregas por fase

| Fase | Contenido | Criterio de salida |
|---|---|---|
| **E1 — Base de agenda** | Horarios, días no laborables, servicios, variantes, precios y tiempos por sucursal, especialistas, disponibilidad | `fn_disponibilidad` devuelve los huecos del ejemplo de la sección 9 en pruebas |
| **E2 — Reserva pública** | Asistente de 5 pasos, cliente por celular, enlace secreto, pago en sucursal | Reserva E2E en staging sin cuenta y con cliente ligado por celular |
| **E3 — Operación en el admin** | Agenda, detalle, llegada/inicio/fin, cobro, reprogramar, cancelar, por confirmar | Recepción atiende y cobra un día completo de pruebas |
| **E4 — Pagos en línea** | Anticipo y total con Mercado Pago, SPEI por validar | Pago sandbox aplicado una sola vez y reconciliado |
| **E5 — Consultas y avisos** | C1 a C6, confirmación y recordatorio | Consultas cuadran contra los datos de prueba |
| **E6 — Comercial** | Paquetes, promociones por horario, lista de espera, corte de caja | |

El plan de tareas atómicas está en [`task/10-Estetica`](task/10-Estetica/README.md).

---

## 22. Riesgos

| Riesgo | Prevención |
|---|---|
| Citas empalmadas por concurrencia | Apartado + restricción de exclusión en BD + prueba de concurrencia (EST-039) |
| Duraciones mal capturadas | Guardar duración real y mostrar diferencias en la ficha del servicio |
| Reservaciones falsas o abuso del celular de otra persona | Turnstile, límite por celular, el sitio nunca muestra datos, confirmación por enlace |
| Clientas que no llegan | Recordatorios con confirmar, anticipo por historial |
| Zona horaria | Fechas en `timestamptz`; la sucursal define su zona (México sin horario de verano, pero configurable) |
| Datos personales y fotos | Aviso de privacidad (LFPDPPP), consentimiento explícito para fotos, permisos por rol |
| Choque con reglas existentes de clientes (D-34) | D-58 lo acota a reservaciones y conserva D-34 para la factura |

---

## 23. Preguntas abiertas

| ID | Pregunta | Propuesta |
|---|---|---|
| PA-E01 | ¿Un especialista puede trabajar en dos sucursales? D-44 limita a una sucursal por usuario no Administrador | Mantener D-44 en E1; abrir excepción para especialistas si el negocio lo confirma |
| PA-E02 | ¿El anticipo es porcentaje o monto fijo por servicio? | Porcentaje por política, con monto fijo opcional por servicio |
| PA-E03 | ¿Se cobra la valoración previa? | Gratis por omisión; costo abonable configurable |
| PA-E04 | ¿WhatsApp con API oficial desde el inicio? | Botón "Enviar por WhatsApp" en E2; API oficial en E5 |
| PA-E05 | ¿Las fotos de antes/después se pueden publicar en la web? | Solo con consentimiento separado y explícito |
