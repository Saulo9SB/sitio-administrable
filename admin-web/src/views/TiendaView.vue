<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Textarea from 'primevue/textarea'
import ToggleSwitch from 'primevue/toggleswitch'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import { clabeValida } from '@/auth/validaciones'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'

/**
 * ADM-028: configuración de la tienda y métodos de pago (API-047). CLABE validada en vivo; si se
 * intenta dejar sin métodos activos, se explica por qué no se puede antes de llamar a la API.
 */
interface Metodo {
  clave: string
  nombre: string
  activo: boolean
  vencimientoMinutos: number | null
}
interface Tienda {
  tiendaAbierta: boolean
  mensajeCerrada: string | null
  spei: { banco: string | null; titular: string | null; clabe: string | null } | null
  whatsappPedidos: string | null
  umbralPocasExistencias: number
  limitePedidosPorIp: number
  metodosPago: Metodo[]
  modificado: { updatedAt: string; updatedBy: string }
}

const form = useErroresFormulario()
const tienda = ref<Tienda>()
const spei = ref({ banco: '', titular: '', clabe: '' })
const guardado = ref('')

const clabeError = computed(() =>
  spei.value.clabe && !clabeValida(spei.value.clabe)
    ? 'La CLABE debe tener 18 dígitos y un dígito de control válido.'
    : undefined,
)
const sinMetodos = computed(() => !!tienda.value && !tienda.value.metodosPago.some((m) => m.activo))

onMounted(async () => {
  tienda.value = await api<Tienda>('/store-settings')
  spei.value = {
    banco: tienda.value.spei?.banco ?? '',
    titular: tienda.value.spei?.titular ?? '',
    clabe: tienda.value.spei?.clabe ?? '',
  }
})

async function guardar() {
  const t = tienda.value
  if (!t) return
  form.limpiar()
  guardado.value = ''
  if (sinMetodos.value) {
    form.general.value =
      'La tienda necesita al menos un método de pago activo para recibir pedidos: activa uno antes de guardar.'
    return
  }
  if (clabeError.value) form.fijar('spei.clabe', clabeError.value)
  if (form.hayErrores.value) return
  const conSpei = spei.value.banco || spei.value.titular || spei.value.clabe
  try {
    tienda.value = await api<Tienda>('/store-settings', {
      method: 'PUT',
      body: {
        tiendaAbierta: t.tiendaAbierta,
        mensajeCerrada: t.mensajeCerrada,
        spei: conSpei ? spei.value : null,
        whatsappPedidos: t.whatsappPedidos,
        umbralPocasExistencias: t.umbralPocasExistencias,
        limitePedidosPorIp: t.limitePedidosPorIp,
        metodosPago: t.metodosPago.map((m) => ({
          clave: m.clave,
          activo: m.activo,
          vencimientoMinutos: m.vencimientoMinutos,
        })),
      },
    })
    guardado.value = 'Configuración guardada. La tienda la mostrará en unos minutos.'
  } catch (e) {
    form.capturar(e)
  }
}

const etiquetas = {
  'spei.clabe': 'CLABE',
  mensajeCerrada: 'Mensaje de tienda cerrada',
  metodosPago: 'Métodos de pago',
}
</script>

<template>
  <section class="vista tienda">
    <h1>Tienda y pagos</h1>
    <ModificadoPor :modificado="tienda?.modificado" />
    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="guardado" severity="success" data-testid="guardado">{{ guardado }}</Message>

    <form v-if="tienda" class="form" @submit.prevent="guardar">
      <label class="fila">
        <ToggleSwitch
          v-model="tienda.tiendaAbierta"
          input-id="campo-abierta"
          data-testid="abierta"
        />
        Tienda abierta (recibe pedidos)
      </label>
      <template v-if="!tienda.tiendaAbierta">
        <label for="campo-mensajeCerrada">Mensaje para los clientes</label>
        <Textarea
          id="campo-mensajeCerrada"
          v-model="tienda.mensajeCerrada"
          maxlength="200"
          rows="2"
        />
      </template>

      <fieldset>
        <legend>Métodos de pago</legend>
        <div v-for="m in tienda.metodosPago" :key="m.clave" class="metodo">
          <label class="fila">
            <ToggleSwitch
              v-model="m.activo"
              :input-id="`metodo-${m.clave}`"
              :data-testid="`metodo-${m.clave}`"
            />
            {{ m.nombre }}
          </label>
          <span v-if="m.clave === 'efectivo_domicilio'" class="texto-secundario"
            >Sin vencimiento automático</span
          >
          <label v-else class="fila">
            Vence en
            <InputNumber
              v-model="m.vencimientoMinutos"
              :min="5"
              :max="10080"
              suffix=" min"
              :input-id="`vence-${m.clave}`"
            />
          </label>
        </div>
        <small v-if="sinMetodos" class="campo__error" data-testid="sin-metodos">
          Activa al menos un método: sin ninguno, los clientes no podrían pagar sus pedidos.
        </small>
      </fieldset>

      <fieldset>
        <legend>Datos para transferencia SPEI</legend>
        <label for="campo-spei.banco">Banco</label>
        <InputText id="campo-spei.banco" v-model="spei.banco" maxlength="60" />
        <label for="campo-spei.titular">Titular</label>
        <InputText id="campo-spei.titular" v-model="spei.titular" maxlength="120" />
        <label for="campo-spei.clabe">CLABE</label>
        <InputText
          id="campo-spei.clabe"
          v-model="spei.clabe"
          inputmode="numeric"
          maxlength="22"
          :invalid="!!clabeError"
          data-testid="clabe"
        />
        <small v-if="clabeError" class="campo__error" data-testid="error-clabe">{{
          clabeError
        }}</small>
      </fieldset>

      <label for="campo-whatsapp">WhatsApp de pedidos (con código de país)</label>
      <InputText
        id="campo-whatsapp"
        v-model="tienda.whatsappPedidos"
        inputmode="tel"
        maxlength="20"
      />
      <label for="campo-umbral">Avisar "últimas piezas" cuando queden</label>
      <InputNumber v-model="tienda.umbralPocasExistencias" input-id="campo-umbral" :min="0" />

      <Button type="submit" label="Guardar" data-testid="guardar-tienda" />
    </form>
  </section>
</template>

<style scoped>
.form {
  display: grid;
  gap: 0.75rem;
  max-width: 38rem;
}

fieldset {
  display: grid;
  gap: 0.5rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.5rem;
}

.fila {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.metodo {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
