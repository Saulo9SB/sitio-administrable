# Backlog — fuera de alcance de la versión 1

Estos temas están explícitamente excluidos por `07-requerimientos-cerrados.md` §1. **No se descomponen todavía**: cuando se aprueben (registrando la decisión en `02-decisiones.md`), cada uno debe pasar por descomposición en tareas XS/S igual que el resto.

| ID | Tema | Motivo de exclusión | Decisión relacionada | Primer paso cuando se apruebe |
|---|---|---|---|---|
| BKL-001 | Timbrado CFDI automático con PAC | Sin CSD, serie, folio ni PAC definidos | D-45 | ADR de selección de PAC |
| BKL-002 | Crédito comercial y complemento de pago PPD | Fuera del núcleo inicial | D-33 | Reglas de límite de crédito y cartera |
| BKL-003 | Pago en OXXO | Posible en v2 | D-14 | Validar comisión y flujo en Mercado Pago |
| BKL-004 | Variantes de producto (talla/medida en un mismo producto) | Se usan productos separados | D-47 | Evidencia operativa de necesidad estable |
| BKL-005 | Conversiones entre unidades (caja→pieza, rollo→metro) | Sin caso operativo confirmado | D-47 | Definir factores y efecto en inventario |
| BKL-006 | Recuperación de contraseña por correo | Fuera de v1; el Administrador restablece | 07 §1 | Configurar SMTP en secretos |
| BKL-007 | Anonimización de datos personales a 2 años | Falta confirmación legal | 07 §8 | Aprobación legal de la política |
| BKL-008 | Costo del producto auditado | Pendiente de confirmación del negocio | 07 §8 | Confirmar uso y permisos de visibilidad |
| BKL-009 | POS externo / sincronización con otros sistemas | Una sola fuente de inventario | D-46 | Identificar sistema y API |
| BKL-010 | Múltiples empresas | Una sola empresa en v1 | D-23 | Revisar filtros por empresa |
| BKL-011 | Notificaciones por WhatsApp Business API | Costo; v1 usa Telegram (INT-008) | 07 §9 | Cotizar proveedor |
| BKL-012 | Menú público administrable | Menú fijo en v1 | D-48 | — |
| BKL-013 | Migrar admin a hosting si la operación lo exige | Admin local en v1 (D-01); recomendado antes de operación crítica | D-01, análisis §5 | Ya cubierto parcialmente por DEP-004 |
