<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import { errorRfc, type TipoPersona } from '@/auth/validaciones'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import SucursalesEmpresa from '@/components/sucursales/SucursalesEmpresa.vue'

/**
 * ADM-009: datos de la empresa (API-009). El tipo de persona filtra régimen fiscal y uso CFDI;
 * el régimen capital solo aplica a moral (al cambiar a física se vacía y se avisa). El RFC se
 * valida en vivo y se escribe en mayúsculas. Debajo, sus sucursales y almacenes (ADM-010).
 */
interface Opcion {
  clave: string
  descripcion: string
}
interface Empresa {
  id: string
  abreviatura: string
  razonSocial: string
  nombreComercial: string | null
  tipoPersona: TipoPersona
  rfc: string
  regimenFiscal: string
  regimenCapitalId: string | null
  usoCfdi: string
  codigoPostalFiscal: string
  modificado: { updatedAt: string; updatedBy: string }
}

const form = useErroresFormulario()
const empresa = ref<Empresa>()
const datos = ref({
  abreviatura: '',
  razonSocial: '',
  nombreComercial: '',
  tipoPersona: '' as TipoPersona | '',
  rfc: '',
  regimenFiscal: '',
  regimenCapitalId: null as string | null,
  usoCfdi: '',
  codigoPostalFiscal: '',
})
const regimenes = ref<Opcion[]>([])
const usos = ref<Opcion[]>([])
const capitales = ref<{ id: string; abreviatura: string }[]>([])
const aviso = ref('')
const guardado = ref('')

const errorRfcVivo = computed(() =>
  datos.value.rfc ? errorRfc(datos.value.rfc, datos.value.tipoPersona) : undefined,
)
const tipos = [
  { valor: 'moral', etiqueta: 'Persona moral' },
  { valor: 'fisica', etiqueta: 'Persona física' },
]

onMounted(async () => {
  capitales.value = await api('/catalogos/regimen-capital?activo=true')
  const lista = await api<Empresa[]>('/empresas')
  if (lista[0]) {
    empresa.value = lista[0]
    const e = lista[0]
    datos.value = { ...e, nombreComercial: e.nombreComercial ?? '' }
  }
})

watch(
  () => datos.value.tipoPersona,
  async (tipo, anterior) => {
    if (!tipo) return
    regimenes.value = await api<Opcion[]>(`/catalogos/sat/regimen-fiscal?tipoPersona=${tipo}`)
    if (!regimenes.value.some((r) => r.clave === datos.value.regimenFiscal))
      datos.value.regimenFiscal = ''
    if (tipo === 'fisica' && datos.value.regimenCapitalId) {
      datos.value.regimenCapitalId = null
      if (anterior) aviso.value = 'Una persona física no lleva régimen capital: lo quitamos.'
    }
  },
)

watch(
  () => [datos.value.tipoPersona, datos.value.regimenFiscal] as const,
  async ([tipo, regimen]) => {
    if (!tipo) return
    usos.value = await api<Opcion[]>(
      `/catalogos/sat/uso-cfdi?tipoPersona=${tipo}${regimen ? `&regimen=${regimen}` : ''}`,
    )
    if (!usos.value.some((u) => u.clave === datos.value.usoCfdi)) datos.value.usoCfdi = ''
  },
)

// RFC, abreviatura y razón social se escriben en mayúsculas.
watch(
  () => datos.value.rfc,
  (v) => (datos.value.rfc = v.toUpperCase()),
)
watch(
  () => datos.value.abreviatura,
  (v) => (datos.value.abreviatura = v.toUpperCase()),
)
watch(
  () => datos.value.razonSocial,
  (v) => (datos.value.razonSocial = v.toUpperCase()),
)

async function guardar() {
  form.limpiar()
  guardado.value = ''
  if (errorRfcVivo.value) form.fijar('rfc', errorRfcVivo.value)
  if (form.hayErrores.value) return
  try {
    const body = { ...datos.value, nombreComercial: datos.value.nombreComercial || null }
    empresa.value = empresa.value
      ? await api<Empresa>(`/empresas/${empresa.value.id}`, { method: 'PUT', body })
      : await api<Empresa>('/empresas', { method: 'POST', body })
    guardado.value = 'Datos de la empresa guardados.'
  } catch (e) {
    form.capturar(e)
  }
}

const etiquetas = {
  rfc: 'RFC',
  regimenFiscal: 'Régimen fiscal',
  usoCfdi: 'Uso CFDI',
  razonSocial: 'Razón social',
}
</script>

<template>
  <section class="vista empresa">
    <h1>Datos de la empresa</h1>
    <ModificadoPor :modificado="empresa?.modificado" />
    <ResumenErrores
      :errores="form.resumen.value"
      :general="form.general.value"
      :etiquetas="etiquetas"
    />
    <Message v-if="aviso" severity="warn" data-testid="aviso-capital">{{ aviso }}</Message>
    <Message v-if="guardado" severity="success" data-testid="guardado">{{ guardado }}</Message>

    <form class="form" @submit.prevent="guardar">
      <label for="campo-tipoPersona">Tipo de persona</label>
      <Select
        v-model="datos.tipoPersona"
        input-id="campo-tipoPersona"
        :options="tipos"
        option-label="etiqueta"
        option-value="valor"
        data-testid="tipo"
      />

      <label for="campo-rfc">RFC</label>
      <InputText
        id="campo-rfc"
        v-model="datos.rfc"
        maxlength="13"
        :invalid="!!errorRfcVivo"
        data-testid="rfc"
      />
      <small v-if="errorRfcVivo" class="campo__error" data-testid="error-rfc">{{
        errorRfcVivo
      }}</small>

      <label for="campo-razonSocial">Razón social (sin régimen capital)</label>
      <InputText id="campo-razonSocial" v-model="datos.razonSocial" maxlength="254" />

      <label for="campo-abreviatura">Abreviatura</label>
      <InputText id="campo-abreviatura" v-model="datos.abreviatura" maxlength="10" />

      <label for="campo-nombreComercial">Nombre comercial</label>
      <InputText id="campo-nombreComercial" v-model="datos.nombreComercial" maxlength="120" />

      <label for="campo-regimenFiscal">Régimen fiscal</label>
      <Select
        v-model="datos.regimenFiscal"
        input-id="campo-regimenFiscal"
        :options="regimenes"
        option-value="clave"
        :option-label="(o: Opcion) => `${o.clave} — ${o.descripcion}`"
        :disabled="!datos.tipoPersona"
      />

      <template v-if="datos.tipoPersona === 'moral'">
        <label for="campo-regimenCapitalId">Régimen capital</label>
        <Select
          v-model="datos.regimenCapitalId"
          input-id="campo-regimenCapitalId"
          :options="capitales"
          option-label="abreviatura"
          option-value="id"
          data-testid="capital"
        />
      </template>

      <label for="campo-usoCfdi">Uso CFDI</label>
      <Select
        v-model="datos.usoCfdi"
        input-id="campo-usoCfdi"
        :options="usos"
        option-value="clave"
        :option-label="(o: Opcion) => `${o.clave} — ${o.descripcion}`"
        :disabled="!datos.tipoPersona"
      />

      <label for="campo-codigoPostalFiscal">Código postal fiscal</label>
      <InputText
        id="campo-codigoPostalFiscal"
        v-model="datos.codigoPostalFiscal"
        inputmode="numeric"
        maxlength="5"
      />

      <Button type="submit" label="Guardar" />
    </form>

    <SucursalesEmpresa v-if="empresa" :empresa-id="empresa.id" />
  </section>
</template>

<style scoped>
.form {
  display: grid;
  gap: 0.5rem;
  max-width: 36rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
