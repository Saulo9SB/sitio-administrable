<script setup lang="ts">
import { formatearPrecio } from '../../utils/catalogo'
import { enlaceWhatsapp } from '../../utils/pagina'
import {
  ESTADOS_ENTREGA,
  ESTADOS_PAGO,
  METODOS_PAGO,
  esperaPago,
  etiquetaEstado,
  formatearClabe,
  formatearFechaHora,
  mensajeWhatsapp,
  type PedidoSeguimiento,
} from '../../utils/pedido'

/**
 * PUB-033: seguimiento del pedido con el enlace privado (token). Folio, productos, totales, estado
 * de pago y entrega, y las instrucciones según el método: datos SPEI, sucursal y plazo para pagar
 * en mostrador, o pago al recibir. No se indexa ni se guarda en cachés compartidas (routeRules).
 */
const route = useRoute()
const token = computed(() => String(route.params.token))
const { data: tienda } = useTienda()

const { data: pedido, error, refresh } = await useFetch<PedidoSeguimiento>(() => `/api/orders/${token.value}`)

const noEncontrado = computed(() => error.value?.statusCode === 404)
const instrucciones = computed(() => pedido.value?.instrucciones ?? {})
const pendiente = computed(() => (pedido.value ? esperaPago(pedido.value) : false))
const whatsapp = computed(() =>
  pedido.value && tienda.value?.whatsappPedidos ? enlaceWhatsapp(tienda.value.whatsappPedidos, mensajeWhatsapp(pedido.value)) : null,
)

const copiado = ref('')
async function copiar(texto: string, que: string) {
  try {
    await navigator.clipboard.writeText(texto)
    copiado.value = `${que} copiada.`
  } catch {
    copiado.value = `No se pudo copiar; selecciona la ${que.toLowerCase()} y cópiala a mano.`
  }
}

useHead({ title: computed(() => (pedido.value ? `Pedido ${pedido.value.folio}` : 'Pedido')) })
useSeoMeta({ robots: 'noindex, nofollow' })
</script>

<template>
  <section class="contenedor pagina">
    <div v-if="noEncontrado" data-testid="pedido-no-encontrado">
      <h1>No encontramos este pedido</h1>
      <p>Revisa que el enlace esté completo. Si el problema sigue, comunícate con la tienda.</p>
      <NuxtLink to="/productos" class="boton">Ver productos</NuxtLink>
    </div>

    <ErrorServicio v-else-if="error" @reintentar="refresh()" />

    <article v-else-if="pedido" class="seguimiento" data-testid="seguimiento">
      <header>
        <h1>Pedido {{ pedido.folio }}</h1>
        <p class="seguimiento__fecha">{{ pedido.clienteNombre }}, lo hiciste el {{ formatearFechaHora(pedido.creadoAt) }}.</p>
      </header>

      <dl class="seguimiento__estados">
        <div>
          <dt>Pago</dt>
          <dd data-testid="estado-pago">{{ etiquetaEstado(ESTADOS_PAGO, pedido.estadoPago) }}</dd>
        </div>
        <div>
          <dt>Entrega</dt>
          <dd data-testid="estado-entrega">{{ etiquetaEstado(ESTADOS_ENTREGA, pedido.estadoEntrega) }}</dd>
        </div>
        <div>
          <dt>Método de pago</dt>
          <dd>{{ etiquetaEstado(METODOS_PAGO, pedido.metodoPago) }}</dd>
        </div>
      </dl>

      <section v-if="pendiente" class="seguimiento__instrucciones" data-testid="instrucciones">
        <h2>Cómo pagar</h2>
        <template v-if="pedido.metodoPago === 'spei'">
          <p>Haz una transferencia SPEI por <strong>{{ formatearPrecio(pedido.total) }}</strong> con estos datos:</p>
          <dl v-if="instrucciones.spei" class="seguimiento__datos" data-testid="datos-spei">
            <div>
              <dt>Banco</dt>
              <dd>{{ instrucciones.spei.banco }}</dd>
            </div>
            <div>
              <dt>Titular</dt>
              <dd>{{ instrucciones.spei.titular }}</dd>
            </div>
            <div v-if="instrucciones.spei.clabe">
              <dt>CLABE</dt>
              <dd>
                <span class="seguimiento__clabe">{{ formatearClabe(instrucciones.spei.clabe) }}</span>
                <button type="button" class="seguimiento__copiar" @click="copiar(instrucciones.spei.clabe!, 'CLABE')">
                  Copiar CLABE
                </button>
              </dd>
            </div>
            <div>
              <dt>Concepto</dt>
              <dd>
                {{ pedido.folio }}
                <button type="button" class="seguimiento__copiar" @click="copiar(pedido.folio, 'Referencia')">Copiar</button>
              </dd>
            </div>
          </dl>
          <p class="seguimiento__nota">Escribe el folio como concepto para que identifiquemos tu pago.</p>
        </template>
        <template v-else-if="pedido.metodoPago === 'efectivo_mostrador'">
          <p>
            Paga <strong>{{ formatearPrecio(pedido.total) }}</strong> en efectivo en la sucursal
            <template v-if="pedido.expiraAt"> antes del <strong>{{ formatearFechaHora(pedido.expiraAt) }}</strong></template>.
            Después de esa hora el pedido se cancela y los productos se liberan.
          </p>
        </template>
        <template v-else-if="pedido.metodoPago === 'efectivo_domicilio'">
          <p>Pagas <strong>{{ formatearPrecio(pedido.total) }}</strong> en efectivo al recibir tu pedido.</p>
        </template>
        <p v-if="copiado" role="status" class="seguimiento__nota">{{ copiado }}</p>
      </section>

      <section class="seguimiento__entrega">
        <h2>{{ pedido.tipoEntrega === 'domicilio' ? 'Entrega a domicilio' : 'Recoger en sucursal' }}</h2>
        <p v-if="pedido.tipoEntrega === 'domicilio' && instrucciones.direccion">
          Colonia {{ instrucciones.direccion.colonia }}, C.P. {{ instrucciones.direccion.cp }}
          <template v-if="instrucciones.zona"> (zona {{ instrucciones.zona }})</template>
        </p>
        <address v-if="instrucciones.sucursal" class="seguimiento__sucursal">
          <strong>{{ instrucciones.sucursal.nombre }}</strong>
          <span v-if="instrucciones.sucursal.direccion">{{ instrucciones.sucursal.direccion }}</span>
          <span v-if="instrucciones.sucursal.horario">Horario: {{ instrucciones.sucursal.horario }}</span>
          <a v-if="instrucciones.sucursal.telefono" :href="`tel:${instrucciones.sucursal.telefono}`">
            {{ instrucciones.sucursal.telefono }}
          </a>
          <a v-if="instrucciones.sucursal.mapaUrl" :href="instrucciones.sucursal.mapaUrl" target="_blank" rel="noopener noreferrer">
            Ver en el mapa
          </a>
        </address>
      </section>

      <section>
        <h2>Productos</h2>
        <ul class="seguimiento__lineas">
          <li v-for="l in pedido.lineas" :key="l.sku" data-testid="linea-pedido">
            <span>{{ l.nombre }}</span>
            <span class="seguimiento__detalle">{{ l.cantidad }} {{ l.unidad }} × {{ formatearPrecio(l.precio) }}</span>
            <span>{{ formatearPrecio(l.subtotal) }}</span>
          </li>
        </ul>
        <dl class="seguimiento__totales">
          <div>
            <dt>Subtotal</dt>
            <dd>{{ formatearPrecio(pedido.subtotal) }}</dd>
          </div>
          <div v-if="pedido.tipoEntrega === 'domicilio'">
            <dt>Envío</dt>
            <dd>{{ pedido.envio ? formatearPrecio(pedido.envio) : 'Gratis' }}</dd>
          </div>
          <div class="seguimiento__total">
            <dt>Total</dt>
            <dd data-testid="total">{{ formatearPrecio(pedido.total) }}</dd>
          </div>
        </dl>
      </section>

      <a v-if="whatsapp" :href="whatsapp" class="boton" target="_blank" rel="noopener noreferrer" data-testid="whatsapp-pedido">
        Preguntar por WhatsApp
      </a>
    </article>
  </section>
</template>

<style scoped>
.seguimiento {
  display: grid;
  gap: var(--space-6, 2rem);
  max-width: 48rem;
}
.seguimiento h2 {
  margin-bottom: var(--space-2);
}
.seguimiento__fecha,
.seguimiento__nota,
.seguimiento__detalle {
  color: var(--text-muted);
}
.seguimiento__estados,
.seguimiento__datos,
.seguimiento__totales {
  display: grid;
  gap: var(--space-2);
  margin: 0;
}
.seguimiento__estados {
  grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
}
.seguimiento__estados div,
.seguimiento__datos div,
.seguimiento__totales div {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: var(--space-2);
}
.seguimiento__estados div {
  flex-direction: column;
  padding: var(--space-3);
  border-radius: var(--radius-md);
  background: var(--surface-sunken);
}
.seguimiento dt {
  color: var(--text-muted);
}
.seguimiento dd {
  margin: 0;
  font-weight: 600;
}
.seguimiento__instrucciones {
  padding: var(--space-4);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
}
.seguimiento__clabe {
  font-variant-numeric: tabular-nums;
  letter-spacing: 0.05em;
}
.seguimiento__copiar {
  min-height: var(--size-touch);
  margin-left: var(--space-2);
  padding: 0 var(--space-2);
  border: 0;
  background: transparent;
  color: var(--primary);
  text-decoration: underline;
  font: inherit;
  font-weight: 400;
  cursor: pointer;
}
.seguimiento__sucursal {
  display: grid;
  gap: var(--space-1, 0.25rem);
  font-style: normal;
}
.seguimiento__lineas {
  display: grid;
  gap: var(--space-2);
  margin: 0 0 var(--space-3);
  padding: 0;
  list-style: none;
}
.seguimiento__lineas li {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: 0 var(--space-3);
  padding-bottom: var(--space-2);
  border-bottom: 1px solid var(--border);
}
.seguimiento__lineas li > :last-child {
  grid-row: 1 / span 2;
  grid-column: 2;
  align-self: center;
}
.seguimiento__total {
  font-size: 1.125rem;
}
</style>
