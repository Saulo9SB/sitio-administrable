# 10-Estetica — Módulo Estética: servicios, agenda y reservaciones

Fuente: [08-estetica-agenda-reservas.md](../../08-estetica-agenda-reservas.md) y decisiones D-57 a D-67 en [02-decisiones.md](../../02-decisiones.md). Mismas reglas que el resto del plan: una tarea = una rama = un PR pequeño; las migraciones se despliegan antes que el código que las usa.

- **40 tareas**, ninguna mayor a M. Esfuerzo estimado: **161.5 h**.
- Prefijo **EST**. Las tareas reutilizan lo ya hecho en seguridad, sucursales, clientes, tema y Mercado Pago.

## Hitos

| Hito | Objetivo |
|---|---|
| **E1** | Base de agenda: horarios, servicios, precios, tiempos, especialistas y disponibilidad |
| **E2** | Reserva pública sin cuenta con cliente por celular |
| **E3** | Operación en el admin: agenda, atención, cobro, reprogramar y cancelar |
| **E4** | Pagos en línea: anticipo y total con Mercado Pago, SPEI |
| **E5** | Consultas y avisos |
| **E6** | Comercial: paquetes, promociones por horario, lista de espera y corte de caja |

## Tareas

| ID | Tarea | Hito | Tamaño | Tiempo | Riesgo | Depende de |
|---|---|---|---|---|---|---|
| [EST-001](EST-001.md) | Registrar el módulo Estética en el README, el índice de documentos y el plan | E1 | XS | 0.5h | LOW | — |
| [EST-002](EST-002.md) | Paleta predefinida Estética en packages/tema y semilla de paleta_tema | E1 | S | 2h | LOW | — |
| [EST-003](EST-003.md) | Tablas de horario de sucursal, días no laborables y horarios especiales | E1 | S | 3h | MEDIUM | — |
| [EST-004](EST-004.md) | Semilla de festivos oficiales por año | E1 | XS | 1h | LOW | EST-003 |
| [EST-005](EST-005.md) | Tablas de categorías, servicios, fotos, variantes y requisitos | E1 | S | 4h | MEDIUM | — |
| [EST-006](EST-006.md) | Tablas de servicios por sucursal, listas de precios y tiempos | E1 | S | 4h | HIGH | EST-005 |
| [EST-007](EST-007.md) | Tablas de especialistas: perfil, horario, habilidades, ausencias y bloqueos | E1 | S | 3h | MEDIUM | EST-003 |
| [EST-008](EST-008.md) | Tablas de reservación, cita, venta y pago de servicios con restricción de exclusión | E1 | M | 6h | CRITICAL | EST-006, EST-007 |
| [EST-009](EST-009.md) | Campos nuevos en cliente: origen, inasistencias, consentimientos | E1 | XS | 1h | MEDIUM | — |
| [EST-010](EST-010.md) | Función fn_disponibilidad | E1 | M | 8h | CRITICAL | EST-008 |
| [EST-011](EST-011.md) | API admin: horario de sucursal, días no laborables y horarios especiales | E1 | S | 4h | MEDIUM | EST-003 |
| [EST-012](EST-012.md) | API admin: servicios, fotos, variantes y requisitos (paginada) | E1 | S | 4h | MEDIUM | EST-005 |
| [EST-013](EST-013.md) | API admin: servicios por sucursal, listas de precios y tiempos | E1 | S | 4h | HIGH | EST-006 |
| [EST-014](EST-014.md) | API admin: especialistas (horario, habilidades, ausencias) | E1 | S | 4h | MEDIUM | EST-007 |
| [EST-015](EST-015.md) | Admin: páginas de horario de sucursal, días no laborables y horarios especiales | E1 | S | 4h | MEDIUM | EST-011 |
| [EST-016](EST-016.md) | Admin: páginas de categorías y servicios (lista paginada, nuevo, editar) | E1 | S | 4h | MEDIUM | EST-012 |
| [EST-017](EST-017.md) | Admin: precio y tiempo por sucursal y listas de precios | E1 | S | 4h | HIGH | EST-013, EST-016 |
| [EST-018](EST-018.md) | Admin: página de especialistas | E1 | S | 4h | MEDIUM | EST-014 |
| [EST-038](EST-038.md) | Permisos del módulo en la semilla y en la matriz (DOC-003) | E1 | S | 2h | HIGH | EST-011 |
| [EST-019](EST-019.md) | Funciones de reserva pública: apartar, crear, expirar | E2 | M | 6h | CRITICAL | EST-010, EST-009 |
| [EST-020](EST-020.md) | Rutas de servidor Nuxt para disponibilidad y reserva | E2 | S | 4h | HIGH | EST-019 |
| [EST-021](EST-021.md) | Sitio público: páginas de servicios, categoría y detalle | E2 | S | 4h | MEDIUM | EST-020 |
| [EST-022](EST-022.md) | Sitio público: asistente Reservar de 5 pasos con un paso por ruta | E2 | M | 8h | HIGH | EST-020, EST-021 |
| [EST-023](EST-023.md) | Sitio público: confirmación y Mi cita con enlace secreto | E2 | S | 4h | HIGH | EST-022 |
| [EST-039](EST-039.md) | Prueba de concurrencia: 20 reservas al mismo hueco | E2 | S | 3h | CRITICAL | EST-019 |
| [EST-040](EST-040.md) | E2E de reserva sin cuenta con cliente ligado por celular | E2 | S | 3h | HIGH | EST-023 |
| [EST-024](EST-024.md) | Admin: agenda del día (lista y por especialista), semanal y mensual | E3 | M | 8h | HIGH | EST-008 |
| [EST-025](EST-025.md) | API y página: detalle de cita con llegada, inicio y fin | E3 | S | 4h | MEDIUM | EST-024 |
| [EST-026](EST-026.md) | API y página: cobro de cita | E3 | S | 4h | CRITICAL | EST-025 |
| [EST-027](EST-027.md) | Admin: nueva reservación (asistente de 4 pasos) | E3 | S | 4h | HIGH | EST-019, EST-024 |
| [EST-028](EST-028.md) | Reprogramar, cancelar y no asistió con políticas | E3 | S | 4h | HIGH | EST-025 |
| [EST-029](EST-029.md) | Página Por confirmar y página Transferencias por validar | E3 | S | 3h | MEDIUM | EST-024 |
| [EST-030](EST-030.md) | Inicio del admin con imagen de bienvenida y resumen del día | E3 | S | 3h | LOW | EST-024 |
| [EST-031](EST-031.md) | Anticipo y pago total con Mercado Pago para reservaciones | E4 | S | 4h | CRITICAL | EST-019 |
| [EST-032](EST-032.md) | Notificaciones de reservación: confirmación, recordatorio y cambios | E5 | S | 4h | MEDIUM | EST-023 |
| [EST-033](EST-033.md) | Consultas C1 a C6 con filtros en la URL y exportación | E5 | M | 8h | MEDIUM | EST-026 |
| [EST-034](EST-034.md) | Paquetes por sesiones con apartado y consumo | E6 | M | 6h | HIGH | EST-026 |
| [EST-035](EST-035.md) | Promociones por servicio y por día y horario con cupo | E6 | S | 4h | MEDIUM | EST-010 |
| [EST-036](EST-036.md) | Lista de espera con oferta automática | E6 | S | 4h | MEDIUM | EST-028 |
| [EST-037](EST-037.md) | Corte de caja diario por sucursal | E6 | S | 3h | MEDIUM | EST-026 |
