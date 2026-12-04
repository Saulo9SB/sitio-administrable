<script setup lang="ts">
import { computed, ref } from 'vue'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Textarea from 'primevue/textarea'

import { api, ApiError } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import { Permisos } from '@/auth/permissions'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { useSessionStore } from '@/stores/session'
import {
  accionesDisponibles,
  estaPagado,
  etiquetaAvanzar,
  ETIQUETA_ENTREGA,
  reembolsoTotalPermitido,
  siguienteEntrega,
  type PedidoParaAcciones,
} from './acciones'
import { ETIQUETA_METODO } from './filtros'

/**
 * ADM-033: acciones sobre un pedido (API-053 a API-058): registrar pago, avanzar la entrega,
 * entregar y cobrar, entregar como excepción, cancelar, reembolsar y atender un pago tardío.
 * Solo se muestran las que proceden según el estado y los permisos. Cancelar y reembolsar piden
 * motivo en un modal. Un 409 (el pedido cambió mientras tanto) avisa al padre para que recargue.
 */
const props = defineProps<{ pedido: PedidoParaAcciones & { id: string; folio: string } }>()
const emit = defineEmits<{ actualizado: [mensaje: string]; conflicto: [mensaje: string] }>()

const session = useSessionStore()
const acciones = computed(() =>
  accionesDisponibles(props.pedido, {
    gestionar: session.puede(Permisos.pedidosGestionar),
    marcarPagado: session.puede(Permisos.pedidosMarcarPagado),
  }),
)
const tiene = (a: string) => acciones.value.includes(a as never)
const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })

const form = useErroresFormulario()
const procesando = ref(false)
const abierto = ref<
  'pagar' | 'cobrar' | 'excepcion' | 'cancelar' | 'reembolsar' | 'pago-tardio' | null
>(null)
const visible = (nombre: NonNullable<typeof abierto.value>) =>
  computed({
    get: () => abierto.value === nombre,
    set: (v: boolean) => {
      if (!v && abierto.value === nombre) abierto.value = null
    },
  })
const verPagar = visible('pagar')
const verCobrar = visible('cobrar')
const verExcepcion = visible('excepcion')
const verCancelar = visible('cancelar')
const verReembolsar = visible('reembolsar')
const verPagoTardio = visible('pago-tardio')

// Datos de los modales.
const METODOS_MANUALES = ['efectivo_mostrador', 'efectivo_domicilio', 'spei'].map((valor) => ({
  valor,
  etiqueta: ETIQUETA_METODO[valor] ?? valor,
}))
const metodo = ref('efectivo_mostrador')
const referencia = ref('')
const monto = ref<number | null>(null)
const motivo = ref('')

function abrir(nombre: NonNullable<typeof abierto.value>) {
  form.limpiar()
  referencia.value = ''
  motivo.value = ''
  metodo.value = METODOS_MANUALES.some((m) => m.valor === props.pedido.metodoPago)
    ? props.pedido.metodoPago
    : 'efectivo_mostrador'
  monto.value = reembolsoTotalPermitido(props.pedido) ? props.pedido.total : null
  abierto.value = nombre
}

/** Ejecuta la acción; un 409 cierra el modal y pide recargar con la explicación. */
async function ejecutar(trabajo: () => Promise<unknown>, mensaje: string) {
  procesando.value = true
  form.limpiar()
  try {
    await trabajo()
    abierto.value = null
    emit('actualizado', mensaje)
  } catch (e) {
    if (e instanceof ApiError && e.status === 409) {
      abierto.value = null
      emit('conflicto', e.message)
    } else {
      form.capturar(e)
    }
  } finally {
    procesando.value = false
  }
}

const ruta = (accion: string) => `/orders/${props.pedido.id}/${accion}`

function registrarPago() {
  return ejecutar(
    () =>
      api(ruta('payments'), {
        method: 'POST',
        body: { metodo: metodo.value, referencia: referencia.value.trim() || null },
      }),
    `Pago registrado en ${props.pedido.folio}.`,
  )
}

function avanzar() {
  const estado = siguienteEntrega(props.pedido)!
  return ejecutar(
    () => api(ruta('fulfillment'), { method: 'PUT', body: { estado, motivo: null } }),
    `${props.pedido.folio}: ${ETIQUETA_ENTREGA[estado]}.`,
  )
}

function entregarYCobrar() {
  return ejecutar(
    () => api(ruta('deliver-and-pay'), { method: 'POST', body: { referencia: null } }),
    `${props.pedido.folio} entregado y cobrado.`,
  )
}

function entregarExcepcion(m: string | undefined) {
  return ejecutar(
    () => api(ruta('fulfillment'), { method: 'PUT', body: { estado: 'entregado', motivo: m } }),
    `${props.pedido.folio} entregado como excepción administrativa.`,
  )
}

function cancelar(m: string | undefined) {
  return ejecutar(
    () => api(ruta('cancel'), { method: 'POST', body: { motivo: m } }),
    estaPagado(props.pedido)
      ? `${props.pedido.folio} cancelado. Falta registrar el reembolso.`
      : `${props.pedido.folio} cancelado; la mercancía apartada regresó al inventario.`,
  )
}

function reembolsar() {
  if (!motivo.value.trim()) form.fijar('motivo', 'Escribe el motivo del reembolso.')
  const total = reembolsoTotalPermitido(props.pedido)
  if (monto.value === null || monto.value <= 0)
    form.fijar('monto', 'Escribe el monto a reembolsar.')
  else if (monto.value > props.pedido.total)
    form.fijar('monto', `El monto no puede pasar del total (${moneda.format(props.pedido.total)}).`)
  else if (!total && monto.value === props.pedido.total)
    form.fijar(
      'monto',
      'Para reembolsar todo, primero cancela el pedido; mientras esté en curso solo procede un reembolso parcial.',
    )
  if (form.hayErrores.value) return
  // Monto vacío = reembolso total (API-058).
  const esTotal = total && monto.value === props.pedido.total
  return ejecutar(
    () =>
      api(ruta('refund'), {
        method: 'POST',
        body: {
          monto: esTotal ? null : monto.value,
          referencia: referencia.value.trim() || null,
          motivo: motivo.value.trim(),
        },
      }),
    `Reembolso registrado en ${props.pedido.folio}.`,
  )
}

function atenderPagoTardio(decision: 'surtir' | 'reembolsar') {
  form.limpiar()
  if (decision === 'reembolsar' && !motivo.value.trim()) {
    form.fijar('motivo', 'Escribe el motivo del reembolso.')
    return
  }
  return ejecutar(
    () =>
      api(ruta('late-payment'), {
        method: 'POST',
        body: {
          decision,
          motivo: motivo.value.trim() || null,
          referencia: referencia.value.trim() || null,
        },
      }),
    decision === 'surtir'
      ? `${props.pedido.folio}: se surtirá con el pago tardío.`
      : `${props.pedido.folio}: pago tardío reembolsado y pedido cancelado.`,
  )
}

const etiquetas = { metodo: 'Método', referencia: 'Referencia', monto: 'Monto', motivo: 'Motivo' }
</script>

<template>
  <div v-if="acciones.length" class="acciones-pedido" data-testid="acciones-pedido">
    <Button
      v-if="tiene('pagar')"
      label="Registrar pago"
      icon="pi pi-wallet"
      size="small"
      data-testid="accion-pagar"
      @click="abrir('pagar')"
    />
    <Button
      v-if="tiene('avanzar')"
      :label="etiquetaAvanzar(pedido)"
      icon="pi pi-arrow-right"
      size="small"
      :loading="procesando && !abierto"
      data-testid="accion-avanzar"
      @click="avanzar"
    />
    <Button
      v-if="tiene('entregar-cobrar')"
      label="Entregar y cobrar"
      icon="pi pi-check"
      size="small"
      data-testid="accion-entregar-cobrar"
      @click="abrir('cobrar')"
    />
    <Button
      v-if="tiene('entregar-excepcion')"
      label="Entregar sin pago"
      icon="pi pi-exclamation-triangle"
      size="small"
      severity="warn"
      data-testid="accion-entregar-excepcion"
      @click="abrir('excepcion')"
    />
    <Button
      v-if="tiene('pago-tardio')"
      label="Atender pago tardío"
      icon="pi pi-clock"
      size="small"
      severity="warn"
      data-testid="accion-pago-tardio"
      @click="abrir('pago-tardio')"
    />
    <Button
      v-if="tiene('reembolsar')"
      label="Reembolsar"
      icon="pi pi-replay"
      size="small"
      severity="secondary"
      data-testid="accion-reembolsar"
      @click="abrir('reembolsar')"
    />
    <Button
      v-if="tiene('cancelar')"
      label="Cancelar pedido"
      icon="pi pi-times"
      size="small"
      severity="danger"
      text
      data-testid="accion-cancelar"
      @click="abrir('cancelar')"
    />

    <!-- Registrar pago manual (API-053) -->
    <Dialog
      v-model:visible="verPagar"
      modal
      header="Registrar pago"
      :draggable="false"
      :pt="{ root: { 'data-testid': 'dialogo-pago' } }"
    >
      <ResumenErrores
        :errores="form.resumen.value"
        :general="form.general.value"
        :etiquetas="etiquetas"
      />
      <form id="form-pago" class="form" @submit.prevent="registrarPago">
        <p>Total: {{ moneda.format(pedido.total) }}</p>
        <label for="pago-metodo">Método</label>
        <Select
          v-model="metodo"
          input-id="pago-metodo"
          :options="METODOS_MANUALES"
          option-label="etiqueta"
          option-value="valor"
        />
        <label for="pago-referencia">Referencia (opcional)</label>
        <InputText id="pago-referencia" v-model="referencia" maxlength="120" />
      </form>
      <template #footer>
        <Button label="Volver" text severity="secondary" @click="verPagar = false" />
        <Button
          type="submit"
          form="form-pago"
          label="Registrar pago"
          :loading="procesando"
          data-testid="confirmar-pago"
        />
      </template>
    </Dialog>

    <ConfirmarAccion
      v-model:visible="verCobrar"
      titulo="Entregar y cobrar"
      :mensaje="`Se registrará el cobro de ${moneda.format(pedido.total)} en efectivo y el pedido quedará entregado.`"
      accion="Entregar y cobrar"
      :peligro="false"
      :procesando="procesando"
      @confirmar="entregarYCobrar"
    />

    <ConfirmarAccion
      v-model:visible="verExcepcion"
      titulo="Entregar sin pago"
      mensaje="El pedido no está pagado. Se entregará como excepción administrativa y quedará registrado quién lo autorizó."
      accion="Entregar sin pago"
      motivo="Motivo de la excepción"
      :procesando="procesando"
      @confirmar="entregarExcepcion"
    />

    <ConfirmarAccion
      v-model:visible="verCancelar"
      :titulo="`Cancelar ${pedido.folio}`"
      :mensaje="
        estaPagado(pedido)
          ? 'La mercancía regresará al inventario. El pedido está cobrado: después tendrás que registrar el reembolso.'
          : 'La mercancía apartada regresará al inventario. Cancelar no se puede deshacer.'
      "
      accion="Cancelar pedido"
      motivo="Motivo de la cancelación"
      :procesando="procesando"
      @confirmar="cancelar"
    />

    <!-- Reembolso (API-058) -->
    <Dialog
      v-model:visible="verReembolsar"
      modal
      header="Registrar reembolso"
      :draggable="false"
      :pt="{ root: { 'data-testid': 'dialogo-reembolso' } }"
    >
      <ResumenErrores
        :errores="form.resumen.value"
        :general="form.general.value"
        :etiquetas="etiquetas"
      />
      <form id="form-reembolso" class="form" @submit.prevent="reembolsar">
        <p v-if="!reembolsoTotalPermitido(pedido)" class="texto-secundario">
          El pedido sigue en curso: solo procede un reembolso parcial. Para devolver todo, cancélalo
          primero.
        </p>
        <label for="reembolso-monto">Monto (total {{ moneda.format(pedido.total) }})</label>
        <InputNumber
          v-model="monto"
          input-id="reembolso-monto"
          mode="currency"
          currency="MXN"
          locale="es-MX"
          :min="0"
          :invalid="!!form.de('monto')"
          data-testid="reembolso-monto"
        />
        <label for="reembolso-referencia">Referencia (opcional)</label>
        <InputText id="reembolso-referencia" v-model="referencia" maxlength="120" />
        <label for="reembolso-motivo">Motivo</label>
        <Textarea
          id="reembolso-motivo"
          v-model="motivo"
          rows="3"
          :invalid="!!form.de('motivo')"
          data-testid="reembolso-motivo"
        />
      </form>
      <template #footer>
        <Button label="Volver" text severity="secondary" @click="verReembolsar = false" />
        <Button
          type="submit"
          form="form-reembolso"
          label="Registrar reembolso"
          severity="danger"
          :loading="procesando"
          data-testid="confirmar-reembolso"
        />
      </template>
    </Dialog>

    <!-- Pago tardío (API-057) -->
    <Dialog
      v-model:visible="verPagoTardio"
      modal
      header="Pago después del vencimiento"
      :draggable="false"
      :pt="{ root: { 'data-testid': 'dialogo-pago-tardio' } }"
    >
      <ResumenErrores
        :errores="form.resumen.value"
        :general="form.general.value"
        :etiquetas="etiquetas"
      />
      <p>
        El pago llegó después de que el pedido venció. Decide si se surte (se vuelve a apartar la
        mercancía si hay) o si se reembolsa y se cancela.
      </p>
      <div class="form">
        <label for="tardio-motivo">Motivo (obligatorio para reembolsar)</label>
        <Textarea
          id="tardio-motivo"
          v-model="motivo"
          rows="3"
          :invalid="!!form.de('motivo')"
          data-testid="tardio-motivo"
        />
        <label for="tardio-referencia">Referencia del reembolso (opcional)</label>
        <InputText id="tardio-referencia" v-model="referencia" maxlength="120" />
      </div>
      <template #footer>
        <Button label="Volver" text severity="secondary" @click="verPagoTardio = false" />
        <Button
          label="Reembolsar y cancelar"
          severity="danger"
          outlined
          :loading="procesando"
          data-testid="tardio-reembolsar"
          @click="atenderPagoTardio('reembolsar')"
        />
        <Button
          label="Surtir pedido"
          :loading="procesando"
          data-testid="tardio-surtir"
          @click="atenderPagoTardio('surtir')"
        />
      </template>
    </Dialog>
  </div>
</template>

<style scoped>
.acciones-pedido {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-block: 0.75rem;
}
.form {
  display: grid;
  gap: 0.5rem;
  min-width: min(26rem, 80vw);
}
</style>
