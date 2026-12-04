<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import AutoComplete, { type AutoCompleteCompleteEvent } from 'primevue/autocomplete'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'

import { api, ApiError } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import {
  excedeDecimales,
  explicarAjuste,
  pasoDe,
  type AlmacenOpcion,
  type Existencia,
  type TipoMovimiento,
  type UnidadMedida,
} from './inventario'

/**
 * ADM-026: entrada de mercancía (API-042) o ajuste ± con motivo (API-043). El stepper avanza según
 * la unidad del producto (PZA de 1 en 1, KG con sus decimales). Un ajuste que dejaría el físico
 * bajo lo apartado se explica con los números del almacén antes de enviarlo; si aun así la API
 * responde 409 (`ajuste_invalido`, p. ej. porque entró un pedido), se explica igual.
 */
interface ProductoBuscado {
  id: string
  sku: string
  nombre: string
}

const props = defineProps<{
  tipo: TipoMovimiento
  /** Renglón desde el que se abrió (producto y almacén fijos); sin él se elige el producto. */
  existencia?: Existencia
  existencias: Existencia[]
  almacenes: AlmacenOpcion[]
  unidades: UnidadMedida[]
}>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ guardado: [existencia: Existencia] }>()

const form = useErroresFormulario()
const producto = ref<ProductoBuscado | null>(null)
const sugerencias = ref<ProductoBuscado[]>([])
const almacenId = ref<string | null>(null)
const cantidad = ref<number | null>(null)
const texto = ref('')
const unidad = ref<UnidadMedida>()
const guardando = ref(false)

const esAjuste = computed(() => props.tipo === 'ajuste')
const decimales = computed(() => unidad.value?.decimales ?? 0)
const actual = computed(() =>
  props.existencias.find(
    (e) => e.productoId === producto.value?.id && e.almacenId === almacenId.value,
  ),
)
const explicacion = computed(() =>
  esAjuste.value && cantidad.value !== null
    ? explicarAjuste(actual.value ?? { stock: 0, reservado: 0 }, cantidad.value)
    : undefined,
)

watch(visible, (abierto) => {
  if (!abierto) return
  form.limpiar()
  cantidad.value = null
  texto.value = ''
  unidad.value = undefined
  const e = props.existencia
  producto.value = e ? { id: e.productoId, sku: e.sku, nombre: e.productoNombre } : null
  almacenId.value = e?.almacenId ?? (props.almacenes.length === 1 ? props.almacenes[0]!.id : null)
})

// La unidad del producto define el paso y los decimales del stepper.
watch(producto, async (p) => {
  unidad.value = undefined
  if (!p?.id) return
  try {
    const detalle = await api<{ unidadMedidaId: string | null }>(`/products/${p.id}`)
    unidad.value = props.unidades.find((u) => u.id === detalle.unidadMedidaId)
  } catch {
    unidad.value = undefined
  }
})

async function buscar(e: AutoCompleteCompleteEvent) {
  try {
    const pagina = await api<{ items: ProductoBuscado[] }>(
      `/products?q=${encodeURIComponent(e.query)}&pagina=1&tamano=10`,
    )
    sugerencias.value = pagina.items
  } catch {
    sugerencias.value = []
  }
}

function validar(): boolean {
  if (!producto.value?.id) form.fijar('productoId', 'Elige el producto.')
  if (!almacenId.value) form.fijar('almacenId', 'Elige el almacén.')
  const c = cantidad.value
  if (c === null || (esAjuste.value ? c === 0 : c <= 0))
    form.fijar(
      'cantidad',
      esAjuste.value ? 'El ajuste no puede ser 0.' : 'La cantidad debe ser mayor que 0.',
    )
  else if (excedeDecimales(c, decimales.value))
    form.fijar(
      'cantidad',
      decimales.value === 0
        ? 'La unidad del producto solo admite cantidades enteras.'
        : `La unidad del producto admite hasta ${decimales.value} decimales.`,
    )
  if (esAjuste.value && !texto.value.trim()) form.fijar('motivo', 'Escribe el motivo del ajuste.')
  if (explicacion.value) form.fijar('cantidad', explicacion.value)
  return !form.hayErrores.value
}

async function guardar() {
  form.limpiar()
  if (!validar()) return
  guardando.value = true
  try {
    const base = {
      productoId: producto.value!.id,
      almacenId: almacenId.value!,
      cantidad: cantidad.value!,
    }
    const resultado = esAjuste.value
      ? await api<Existencia>('/inventory/adjustments', {
          method: 'POST',
          body: { ...base, motivo: texto.value.trim() },
        })
      : await api<Existencia>('/inventory/entries', {
          method: 'POST',
          body: { ...base, referencia: texto.value.trim() || null },
        })
    emit('guardado', resultado)
    visible.value = false
  } catch (e) {
    if (e instanceof ApiError && e.code === 'ajuste_invalido') {
      form.general.value = `${e.message} Revisa las existencias: pudieron cambiar por un pedido nuevo.`
    } else {
      form.capturar(e)
    }
  } finally {
    guardando.value = false
  }
}

const etiquetas = {
  productoId: 'Producto',
  almacenId: 'Almacén',
  cantidad: 'Cantidad',
  motivo: 'Motivo',
  referencia: 'Referencia',
}
</script>

<template>
  <Dialog
    v-model:visible="visible"
    modal
    :header="esAjuste ? 'Ajuste de inventario' : 'Entrada de mercancía'"
    :draggable="false"
    :closable="!guardando"
    :pt="{ root: { 'data-testid': 'dialogo-movimiento' } }"
  >
    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :etiquetas="etiquetas"
    />
    <form id="form-movimiento" class="form" @submit.prevent="guardar">
      <label for="mov-producto">Producto</label>
      <p v-if="existencia" id="mov-producto" class="fijo">
        {{ existencia.productoNombre }} <span class="texto-secundario">{{ existencia.sku }}</span>
      </p>
      <AutoComplete
        v-else
        v-model="producto"
        input-id="mov-producto"
        :suggestions="sugerencias"
        :option-label="(p: ProductoBuscado) => `${p.sku} — ${p.nombre}`"
        :delay="300"
        :min-length="2"
        :invalid="!!form.de('productoId')"
        placeholder="Nombre, SKU o código de barras"
        force-selection
        fluid
        data-testid="mov-producto"
        @complete="buscar"
      />

      <label for="mov-almacen">Almacén</label>
      <p v-if="existencia" id="mov-almacen" class="fijo">
        {{ existencia.almacenCodigo }} {{ existencia.almacenNombre }}
      </p>
      <Select
        v-else
        v-model="almacenId"
        input-id="mov-almacen"
        :options="almacenes"
        option-label="etiqueta"
        option-value="id"
        :invalid="!!form.de('almacenId')"
        placeholder="Elige el almacén"
        data-testid="mov-almacen"
      />

      <Message
        v-if="esAjuste && actual"
        severity="secondary"
        :closable="false"
        data-testid="mov-actual"
      >
        Físico {{ actual.stock }} · apartado {{ actual.reservado }} · disponible
        {{ actual.disponible }}
      </Message>

      <label for="mov-cantidad">
        {{ esAjuste ? 'Ajuste (+ suma, − resta)' : 'Cantidad que entra' }}
        <span v-if="unidad" class="texto-secundario">({{ unidad.clave }})</span>
      </label>
      <InputNumber
        v-model="cantidad"
        input-id="mov-cantidad"
        show-buttons
        :step="pasoDe(unidad)"
        :min-fraction-digits="0"
        :max-fraction-digits="decimales"
        :min="esAjuste ? undefined : 0"
        locale="es-MX"
        :invalid="!!form.de('cantidad')"
        data-testid="mov-cantidad"
      />
      <small v-if="explicacion" class="aviso" role="status" data-testid="mov-explicacion">
        {{ explicacion }}
      </small>

      <label for="mov-texto">{{ esAjuste ? 'Motivo' : 'Referencia (factura, remisión…)' }}</label>
      <InputText
        id="mov-texto"
        v-model="texto"
        maxlength="200"
        :invalid="!!form.de(esAjuste ? 'motivo' : 'referencia')"
        data-testid="mov-texto"
      />
    </form>
    <template #footer>
      <Button
        label="Volver"
        severity="secondary"
        text
        :disabled="guardando"
        @click="visible = false"
      />
      <Button
        type="submit"
        form="form-movimiento"
        :label="esAjuste ? 'Aplicar ajuste' : 'Registrar entrada'"
        :loading="guardando"
        data-testid="guardar-movimiento"
      />
    </template>
  </Dialog>
</template>

<style scoped>
.form {
  display: grid;
  gap: 0.5rem;
  min-width: min(28rem, 80vw);
}
.fijo {
  margin: 0;
  font-weight: 600;
}
.aviso {
  color: var(--p-orange-700, #8a4b00);
}
</style>
