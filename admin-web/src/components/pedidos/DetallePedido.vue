<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Message from 'primevue/message'

import { api, ApiError } from '@/api/http'
import EstadoBadge from '@/components/comunes/EstadoBadge.vue'
import AccionesPedido from './AccionesPedido.vue'
import { enlaceLlamar, enlaceWhatsApp } from './contacto'
import { ETIQUETA_METODO, ETIQUETA_TIPO } from './filtros'

/**
 * ADM-032: detalle de un pedido (API-052) para el panel lateral de la lista: cliente, entrega,
 * líneas, totales, factura (con aviso si difiere del cliente del catálogo), pagos e historial.
 * Un 404 es un pedido que no existe o es de otra sucursal (SEC-009).
 * ADM-033: debajo del encabezado, las acciones que proceden; tras cada una (o tras un 409 porque
 * el pedido cambió mientras tanto) se recarga sin perder el aviso.
 */
export interface PedidoDetalleApi {
  id: string
  folio: string
  sucursalNombre: string
  cliente: { id: string | null; nombre: string; telefono: string; correo: string | null }
  tipoEntrega: string
  zona: { id: string; nombre: string } | null
  direccion: Record<string, string | null> | null
  notas: string | null
  metodoPago: string
  estadoPago: string
  estadoEntrega: string
  reserva: string
  reembolsoPendiente: boolean
  subtotal: number
  envio: number
  total: number
  createdAt: string
  expiresAt: string | null
  paidAt: string | null
  requiereFactura: boolean
  datosFactura: Record<string, string | null> | null
  diferenciasFactura: { campo: string; pedido: string | null; cliente: string | null }[]
  lineas: {
    id: string
    nombre: string
    sku: string
    unidad: string
    precioUnitario: number
    cantidad: number
    subtotal: number
  }[]
  pagos: {
    id: string
    metodo: string
    proveedor: string
    estado: string
    monto: number
    referencia: string | null
    usuario: string
    createdAt: string
  }[]
  historial: {
    id: number
    campo: string
    valorAnterior: string | null
    valorNuevo: string
    motivo: string | null
    usuario: string
    ocurridoAt: string
  }[]
}

const props = defineProps<{ id: string }>()
const emit = defineEmits<{ cargado: [pedido: PedidoDetalleApi]; cambiado: [] }>()

const pedido = ref<PedidoDetalleApi | null>(null)
const cargando = ref(false)
const error = ref<string | null>(null)
const aviso = ref<{ tipo: 'success' | 'warn'; texto: string } | null>(null)

/** `silencioso`: recarga sin vaciar el panel (después de una acción). */
async function cargar(silencioso = false) {
  if (!silencioso) {
    cargando.value = true
    pedido.value = null
    aviso.value = null
  }
  error.value = null
  try {
    pedido.value = await api<PedidoDetalleApi>(`/orders/${props.id}`)
    emit('cargado', pedido.value)
  } catch (e) {
    error.value =
      e instanceof ApiError && e.status === 404
        ? 'Pedido no encontrado o de otra sucursal.'
        : 'No pudimos cargar el pedido. Intenta de nuevo.'
  } finally {
    cargando.value = false
  }
}
watch(
  () => props.id,
  () => void cargar(),
  { immediate: true },
)

async function accionHecha(texto: string) {
  aviso.value = { tipo: 'success', texto }
  await cargar(true)
  emit('cambiado')
}

async function accionEnConflicto(texto: string) {
  aviso.value = {
    tipo: 'warn',
    texto: `El pedido cambió mientras tanto y lo recargamos: ${texto}`,
  }
  await cargar(true)
  emit('cambiado')
}
defineExpose({ cargar })

const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const fechaHora = new Intl.DateTimeFormat('es-MX', {
  dateStyle: 'medium',
  timeStyle: 'short',
  timeZone: 'America/Mexico_City',
})
const fecha = (v: string | null) => (v ? fechaHora.format(new Date(v)) : '—')
const telefono = (t: string) =>
  t.length === 10 ? `${t.slice(0, 3)} ${t.slice(3, 6)} ${t.slice(6)}` : t

const RESERVA: Record<string, string> = {
  reservada: 'Mercancía apartada',
  convertida: 'Vendida (salió del inventario)',
  liberada: 'Reserva liberada',
  devuelta: 'Venta devuelta al almacén',
  sin_reserva: 'Sin reserva',
}
const CAMPO_FACTURA: Record<string, string> = {
  rfc: 'RFC',
  razonSocial: 'Razón social',
  regimenFiscal: 'Régimen fiscal',
  usoCfdi: 'Uso del CFDI',
  codigoPostal: 'CP fiscal',
  correo: 'Correo',
}
const CAMPO_HISTORIAL: Record<string, string> = {
  estado_pago: 'Pago',
  estado_entrega: 'Entrega',
  cliente: 'Cliente',
}

const llamar = computed(() => (pedido.value ? enlaceLlamar(pedido.value.cliente.telefono) : null))
const whatsapp = computed(() =>
  pedido.value
    ? enlaceWhatsApp(pedido.value.cliente.telefono, pedido.value.folio, pedido.value.cliente.nombre)
    : null,
)
const imprimir = () => window.print()

const direccionTexto = computed(() => {
  const d = pedido.value?.direccion
  if (!d) return null
  const linea1 = [d.calle, d.numero, d.interior ? `int. ${d.interior}` : null]
    .filter(Boolean)
    .join(' ')
  const linea2 = [d.colonia, d.cp ?? d.codigoPostal, d.municipio, d.estado]
    .filter(Boolean)
    .join(', ')
  return { linea1, linea2, referencias: d.referencias ?? null }
})
</script>

<template>
  <div class="detalle-pedido" :aria-busy="cargando" data-testid="detalle-pedido">
    <p v-if="cargando" role="status">Cargando pedido…</p>
    <Message v-else-if="error" severity="warn" data-testid="error-detalle">
      {{ error }}
    </Message>

    <template v-else-if="pedido">
      <header class="detalle-pedido__encabezado">
        <h2>{{ pedido.folio }}</h2>
        <p class="texto-secundario">{{ fecha(pedido.createdAt) }} · {{ pedido.sucursalNombre }}</p>
        <div class="detalle-pedido__badges">
          <EstadoBadge tipo="pago" :estado="pedido.estadoPago as never" />
          <EstadoBadge tipo="entrega" :estado="pedido.estadoEntrega as never" />
        </div>
        <Message
          v-if="pedido.reembolsoPendiente"
          severity="error"
          data-testid="reembolso-pendiente"
        >
          Cancelado con dinero cobrado: falta registrar el reembolso.
        </Message>
      </header>

      <Message
        v-if="aviso"
        :severity="aviso.tipo"
        :closable="false"
        data-testid="aviso-accion"
        role="status"
      >
        {{ aviso.texto }}
      </Message>
      <AccionesPedido :pedido="pedido" @actualizado="accionHecha" @conflicto="accionEnConflicto" />

      <div class="detalle-pedido__acciones" data-testid="acciones-contacto">
        <a v-if="llamar" :href="llamar" class="detalle-pedido__accion" data-testid="llamar">
          <i class="pi pi-phone" aria-hidden="true" /> Llamar
        </a>
        <a
          v-if="whatsapp"
          :href="whatsapp"
          target="_blank"
          rel="noopener noreferrer"
          class="detalle-pedido__accion"
          data-testid="whatsapp"
        >
          <i class="pi pi-whatsapp" aria-hidden="true" /> WhatsApp
        </a>
        <button
          type="button"
          class="detalle-pedido__accion"
          data-testid="imprimir"
          @click="imprimir"
        >
          <i class="pi pi-print" aria-hidden="true" /> Imprimir nota
        </button>
      </div>

      <section class="detalle-pedido__seccion">
        <h3>Cliente</h3>
        <p>
          <strong>{{ pedido.cliente.nombre }}</strong>
        </p>
        <p>{{ telefono(pedido.cliente.telefono) }}</p>
        <p v-if="pedido.cliente.correo">{{ pedido.cliente.correo }}</p>
      </section>

      <section class="detalle-pedido__seccion">
        <h3>Entrega y pago</h3>
        <p>
          {{ ETIQUETA_TIPO[pedido.tipoEntrega] ?? pedido.tipoEntrega
          }}<template v-if="pedido.zona"> — zona {{ pedido.zona.nombre }}</template>
        </p>
        <template v-if="direccionTexto">
          <p>{{ direccionTexto.linea1 }}</p>
          <p>{{ direccionTexto.linea2 }}</p>
          <p v-if="direccionTexto.referencias" class="texto-secundario">
            Referencias: {{ direccionTexto.referencias }}
          </p>
        </template>
        <p>{{ ETIQUETA_METODO[pedido.metodoPago] ?? pedido.metodoPago }}</p>
        <p v-if="pedido.expiresAt && pedido.estadoPago === 'pendiente'" class="texto-secundario">
          Apartado hasta {{ fecha(pedido.expiresAt) }}
        </p>
        <p v-if="pedido.paidAt" class="texto-secundario">Pagado el {{ fecha(pedido.paidAt) }}</p>
        <p class="texto-secundario" data-testid="reserva">
          Inventario: {{ RESERVA[pedido.reserva] ?? pedido.reserva }}
        </p>
        <p v-if="pedido.notas" class="detalle-pedido__notas">Nota: {{ pedido.notas }}</p>
      </section>

      <section class="detalle-pedido__seccion">
        <h3>Productos</h3>
        <table class="detalle-pedido__tabla">
          <thead>
            <tr>
              <th scope="col">Producto</th>
              <th scope="col" class="num">Cantidad</th>
              <th scope="col" class="num">Precio</th>
              <th scope="col" class="num">Importe</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="l in pedido.lineas" :key="l.id">
              <td>
                {{ l.nombre }}<br /><small class="texto-secundario">{{ l.sku }}</small>
              </td>
              <td class="num">{{ l.cantidad }} {{ l.unidad }}</td>
              <td class="num">{{ moneda.format(l.precioUnitario) }}</td>
              <td class="num">{{ moneda.format(l.subtotal) }}</td>
            </tr>
          </tbody>
          <tfoot>
            <tr>
              <th scope="row" colspan="3">Subtotal</th>
              <td class="num">{{ moneda.format(pedido.subtotal) }}</td>
            </tr>
            <tr>
              <th scope="row" colspan="3">Envío</th>
              <td class="num">{{ moneda.format(pedido.envio) }}</td>
            </tr>
            <tr>
              <th scope="row" colspan="3">Total</th>
              <td class="num" data-testid="total-detalle">
                <strong>{{ moneda.format(pedido.total) }}</strong>
              </td>
            </tr>
          </tfoot>
        </table>
      </section>

      <section v-if="pedido.requiereFactura" class="detalle-pedido__seccion" data-testid="factura">
        <h3>Factura</h3>
        <Message
          v-if="pedido.diferenciasFactura.length"
          severity="warn"
          data-testid="factura-difiere"
        >
          Los datos fiscales del pedido no coinciden con los del cliente del catálogo:
          <ul>
            <li v-for="d in pedido.diferenciasFactura" :key="d.campo">
              {{ CAMPO_FACTURA[d.campo] ?? d.campo }}: pedido «{{ d.pedido ?? '—' }}», cliente «{{
                d.cliente ?? '—'
              }}»
            </li>
          </ul>
        </Message>
        <dl v-if="pedido.datosFactura" class="detalle-pedido__datos">
          <template v-for="(valor, campo) in pedido.datosFactura" :key="campo">
            <dt>{{ CAMPO_FACTURA[campo] ?? campo }}</dt>
            <dd>{{ valor ?? '—' }}</dd>
          </template>
        </dl>
      </section>

      <section class="detalle-pedido__seccion">
        <h3>Pagos</h3>
        <p v-if="!pedido.pagos.length" class="texto-secundario">Sin pagos registrados.</p>
        <ul v-else class="detalle-pedido__lista" data-testid="pagos">
          <li v-for="p in pedido.pagos" :key="p.id">
            {{ fecha(p.createdAt) }} · {{ ETIQUETA_METODO[p.metodo] ?? p.metodo }} ·
            <strong>{{ moneda.format(p.monto) }}</strong> · {{ p.estado }}
            <small v-if="p.referencia" class="texto-secundario"> · Ref. {{ p.referencia }}</small>
            <small class="texto-secundario"> · {{ p.usuario }}</small>
          </li>
        </ul>
      </section>

      <section class="detalle-pedido__seccion">
        <h3>Historial</h3>
        <p v-if="!pedido.historial.length" class="texto-secundario">Sin cambios todavía.</p>
        <ol v-else class="detalle-pedido__lista" data-testid="historial">
          <li v-for="h in pedido.historial" :key="h.id">
            <span class="texto-secundario">{{ fecha(h.ocurridoAt) }}</span> ·
            {{ CAMPO_HISTORIAL[h.campo] ?? h.campo }}: {{ h.valorAnterior ?? '—' }} →
            <strong>{{ h.valorNuevo }}</strong>
            <span class="texto-secundario"> · {{ h.usuario }}</span>
            <span v-if="h.motivo" class="texto-secundario"> · {{ h.motivo }}</span>
          </li>
        </ol>
      </section>

      <!-- ADM-034: nota imprimible. Solo existe en la impresión; cabe en carta y en ticket de 80 mm. -->
      <Teleport to="body">
        <article class="nota-impresion" data-testid="nota-impresion">
          <h1>Pedido {{ pedido.folio }}</h1>
          <p>{{ fecha(pedido.createdAt) }} · {{ pedido.sucursalNombre }}</p>
          <p>
            <strong>{{ pedido.cliente.nombre }}</strong> · {{ telefono(pedido.cliente.telefono) }}
          </p>
          <p>
            {{ ETIQUETA_TIPO[pedido.tipoEntrega] ?? pedido.tipoEntrega }} ·
            {{ ETIQUETA_METODO[pedido.metodoPago] ?? pedido.metodoPago }}
          </p>
          <template v-if="direccionTexto">
            <p>{{ direccionTexto.linea1 }}</p>
            <p>{{ direccionTexto.linea2 }}</p>
            <p v-if="direccionTexto.referencias">Ref.: {{ direccionTexto.referencias }}</p>
          </template>
          <p v-if="pedido.notas">Nota: {{ pedido.notas }}</p>
          <table>
            <tbody>
              <tr v-for="l in pedido.lineas" :key="l.id">
                <td>{{ l.cantidad }} {{ l.unidad }} {{ l.nombre }}</td>
                <td class="num">{{ moneda.format(l.subtotal) }}</td>
              </tr>
            </tbody>
            <tfoot>
              <tr>
                <td>Envío</td>
                <td class="num">{{ moneda.format(pedido.envio) }}</td>
              </tr>
              <tr>
                <th scope="row">Total</th>
                <th class="num">{{ moneda.format(pedido.total) }}</th>
              </tr>
            </tfoot>
          </table>
        </article>
      </Teleport>
    </template>
  </div>
</template>

<style scoped>
.detalle-pedido {
  display: grid;
  gap: 1.25rem;
}
.detalle-pedido p {
  margin: 0 0 0.25rem;
}
.detalle-pedido h2 {
  margin: 0;
}
.detalle-pedido h3 {
  margin: 0 0 0.5rem;
  font-size: 1rem;
}
.detalle-pedido__badges {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block: 0.5rem;
}
.detalle-pedido__notas {
  padding: 0.5rem;
  border-radius: 6px;
  background: var(--p-content-hover-background, #f8fafc);
}
.detalle-pedido__tabla {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.875rem;
}
.detalle-pedido__tabla th,
.detalle-pedido__tabla td {
  padding: 0.375rem 0.25rem;
  border-bottom: 1px solid var(--p-content-border-color, #e2e8f0);
  text-align: left;
  vertical-align: top;
}
.detalle-pedido__tabla .num {
  text-align: right;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}
.detalle-pedido__tabla tfoot th {
  text-align: right;
  font-weight: 400;
}
.detalle-pedido__datos {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: 0.25rem 1rem;
  margin: 0.5rem 0 0;
}
.detalle-pedido__datos dd {
  margin: 0;
}
.detalle-pedido__lista {
  display: grid;
  gap: 0.375rem;
  margin: 0;
  padding-left: 1.25rem;
  font-size: 0.875rem;
}
.detalle-pedido__acciones {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}
.detalle-pedido__accion {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
  min-height: 2.5rem;
  padding: 0 0.875rem;
  border: 1px solid var(--p-content-border-color, #cbd5e1);
  border-radius: 6px;
  background: transparent;
  color: inherit;
  font: inherit;
  text-decoration: none;
  cursor: pointer;
}
</style>

<style>
/* ADM-034: la nota solo se ve al imprimir; todo lo demás se oculta. Sin anchos fijos: se adapta a
   carta y a ticket de 80 mm (el ancho lo pone el papel). */
.nota-impresion {
  display: none;
}
@media print {
  @page {
    margin: 6mm;
  }
  body > *:not(.nota-impresion) {
    display: none !important;
  }
  .nota-impresion {
    display: block;
    max-width: 100%;
    color: #000;
    font:
      11pt/1.3 system-ui,
      sans-serif;
  }
  .nota-impresion h1 {
    margin: 0 0 2mm;
    font-size: 14pt;
  }
  .nota-impresion p {
    margin: 0 0 1mm;
    overflow-wrap: anywhere;
  }
  .nota-impresion table {
    width: 100%;
    margin-top: 2mm;
    border-collapse: collapse;
  }
  .nota-impresion td,
  .nota-impresion th {
    padding: 0.5mm 0;
    border-top: 1px dashed #000;
    text-align: left;
    vertical-align: top;
  }
  .nota-impresion .num {
    padding-left: 2mm;
    text-align: right;
    white-space: nowrap;
  }
}
</style>
