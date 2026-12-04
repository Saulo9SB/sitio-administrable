<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import Column from 'primevue/column'
import DataTable, { type DataTableRowReorderEvent } from 'primevue/datatable'
import Dialog from 'primevue/dialog'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'

import { api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import BuscadorSat, { type OpcionSat } from '@/components/catalogos/BuscadorSat.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { OBJETOS_IMPUESTO, TASAS_IVA, tasaATexto, textoATasa } from '@/components/productos/tipos'
import {
  camposSatCambiados,
  resumenAplicarSat,
  type AplicarSatResultado,
  type Categoria,
  type DatosSat,
} from '@/components/catalogos/categorias'

/**
 * ADM-020: categorías (API-021, API-031). Alta y edición con los datos SAT sugeridos; al cambiar
 * esos datos ofrece aplicarlos a los productos que tienen la categoría como principal, diciendo
 * antes cuántos cambiarán. Desactivar una categoría con productos publicados muestra el motivo
 * que da la API (RN-PR10).
 */
interface UnidadMedida {
  id: string
  nombre: string
  abreviatura: string
  activa: boolean
}

const categorias = ref<Categoria[]>([])
const unidades = ref<UnidadMedida[]>([])
const busqueda = ref('')
const cargando = ref(true)
const lista = useErroresFormulario()

const filtradas = computed(() => {
  const q = busqueda.value.trim().toLowerCase()
  return q
    ? categorias.value.filter((c) => c.nombre.toLowerCase().includes(q) || c.slug.includes(q))
    : categorias.value
})

const unidadesActivas = computed(() => unidades.value.filter((u) => u.activa))

async function cargar() {
  cargando.value = true
  lista.limpiar()
  try {
    const [cats, units] = await Promise.all([
      api<Categoria[]>('/categories'),
      api<UnidadMedida[]>('/unidades-medida'),
    ])
    categorias.value = cats
    unidades.value = units
  } catch (e) {
    lista.capturar(e)
  } finally {
    cargando.value = false
  }
}

onMounted(cargar)

function resumenSat(c: Categoria): string {
  const partes: string[] = []
  if (c.claveProdServSugerida) partes.push(c.claveProdServSugerida)
  if (c.objetoImpuestoSugerido) partes.push(`obj. ${c.objetoImpuestoSugerido}`)
  if (c.tasaIvaSugerida !== null) {
    partes.push(TASAS_IVA.find((t) => t.valor === tasaATexto(c.tasaIvaSugerida))?.etiqueta ?? '')
  }
  return partes.join(' · ') || '—'
}

// ---- Alta y edición
const dialogo = ref(false)
const editando = ref<Categoria>()
const nombre = ref('')
const slug = ref('')
const mostrarEnMenu = ref(false)
const clave = ref<OpcionSat | null>(null)
const unidadId = ref<string | null>(null)
const objeto = ref<string | null>(null)
const tasa = ref('exento')
const guardando = ref(false)
const form = useErroresFormulario()

function abrir(categoria?: Categoria) {
  editando.value = categoria
  nombre.value = categoria?.nombre ?? ''
  slug.value = categoria?.slug ?? ''
  mostrarEnMenu.value = categoria?.mostrarEnMenu ?? false
  clave.value = categoria?.claveProdServSugerida
    ? { clave: categoria.claveProdServSugerida, descripcion: '' }
    : null
  unidadId.value = categoria?.unidadMedidaSugeridaId ?? null
  objeto.value = categoria?.objetoImpuestoSugerido ?? null
  tasa.value = tasaATexto(categoria?.tasaIvaSugerida ?? null)
  form.limpiar()
  dialogo.value = true
  if (clave.value) void describirClave(clave.value.clave)
}

/** La API solo guarda la clave SAT; su descripción se busca en el catálogo (API-008). */
async function describirClave(valor: string) {
  try {
    const opciones = await api<OpcionSat[]>(
      `/catalogos/sat/prod-serv?q=${encodeURIComponent(valor)}`,
    )
    const opcion = opciones.find((o) => o.clave === valor)
    if (opcion && clave.value?.clave === valor) clave.value = opcion
  } catch {
    // Sin descripción se muestra solo la clave.
  }
}

const sinTasa = computed(() => objeto.value === '01')
const puedeIrAlMenu = computed(() => !editando.value || editando.value.activa)

function datosSat(): DatosSat {
  return {
    claveProdServ: clave.value?.clave ?? null,
    objetoImpuesto: objeto.value,
    tasaIva: sinTasa.value ? null : textoATasa(tasa.value),
  }
}

async function guardar() {
  form.limpiar()
  if (!nombre.value.trim()) form.fijar('nombre', 'Es obligatorio.')
  if (form.hayErrores.value) return
  guardando.value = true
  const anterior = editando.value
  const sat = datosSat()
  try {
    const body = {
      nombre: nombre.value,
      slug: slug.value.trim() || null,
      mostrarEnMenu: mostrarEnMenu.value && puedeIrAlMenu.value,
      claveProdServSugerida: sat.claveProdServ,
      unidadMedidaSugeridaId: unidadId.value,
      objetoImpuestoSugerido: sat.objetoImpuesto,
      tasaIvaSugerida: sat.tasaIva,
    }
    const guardada = anterior
      ? await api<Categoria>(`/categories/${anterior.id}`, { method: 'PUT', body })
      : await api<Categoria>('/categories', { method: 'POST', body })
    dialogo.value = false
    await cargar()
    if (anterior) await ofrecerAplicarSat(guardada, anterior)
  } catch (e) {
    form.capturar(e)
  } finally {
    guardando.value = false
  }
}

// ---- Aplicar los datos SAT a los productos (API-031): vista previa y confirmación.
const aplicar = ref(false)
const previa = ref<AplicarSatResultado>()
const pendiente = ref<{ categoria: Categoria; anterior: DatosSat; campos: string[] }>()
const aplicando = ref(false)
const avisoAplicado = ref('')

async function ofrecerAplicarSat(guardada: Categoria, anterior: Categoria) {
  const antes: DatosSat = {
    claveProdServ: anterior.claveProdServSugerida,
    objetoImpuesto: anterior.objetoImpuestoSugerido,
    tasaIva: anterior.tasaIvaSugerida,
  }
  const campos = camposSatCambiados(antes, {
    claveProdServ: guardada.claveProdServSugerida,
    objetoImpuesto: guardada.objetoImpuestoSugerido,
    tasaIva: guardada.tasaIvaSugerida,
  })
  if (campos.length === 0) return
  try {
    const r = await api<AplicarSatResultado>(`/categories/${guardada.id}/apply-sat`, {
      method: 'POST',
      body: { campos, anterior: antes, confirmar: false },
    })
    if (r.total === 0) return
    previa.value = r
    pendiente.value = { categoria: guardada, anterior: antes, campos }
    aplicar.value = true
  } catch (e) {
    lista.capturar(e)
  }
}

async function confirmarAplicar() {
  const p = pendiente.value
  if (!p) return
  aplicando.value = true
  try {
    const r = await api<AplicarSatResultado>(`/categories/${p.categoria.id}/apply-sat`, {
      method: 'POST',
      body: { campos: p.campos, anterior: p.anterior, confirmar: true },
    })
    avisoAplicado.value = `Se actualizaron ${r.total} ${r.total === 1 ? 'producto' : 'productos'}.`
    aplicar.value = false
  } catch (e) {
    aplicar.value = false
    lista.capturar(e)
  } finally {
    aplicando.value = false
  }
}

const textoPrevia = computed(() => (previa.value ? resumenAplicarSat(previa.value) : []))

// ---- Activar y desactivar: si tiene productos publicados la API lo impide y se muestra el motivo.
async function cambiarEstado(categoria: Categoria) {
  lista.limpiar()
  avisoAplicado.value = ''
  try {
    await api(`/categories/${categoria.id}/estado`, {
      method: 'PATCH',
      body: { activo: !categoria.activa },
    })
    await cargar()
  } catch (e) {
    lista.capturar(e)
  }
}

// ---- Orden: arrastrar o subir/bajar; se guarda la lista completa.
async function guardarOrden(nuevas: Categoria[]) {
  const anterior = categorias.value
  categorias.value = nuevas
  try {
    categorias.value = await api<Categoria[]>('/categories/orden', {
      method: 'PUT',
      body: { ids: nuevas.map((c) => c.id) },
    })
  } catch (e) {
    categorias.value = anterior
    lista.capturar(e)
  }
}

function mover(indice: number, delta: -1 | 1) {
  const destino = indice + delta
  if (destino < 0 || destino >= categorias.value.length) return
  const copia = [...categorias.value]
  ;[copia[indice], copia[destino]] = [copia[destino]!, copia[indice]!]
  void guardarOrden(copia)
}

function alReordenar(e: DataTableRowReorderEvent) {
  void guardarOrden(e.value as Categoria[])
}

const buscando = computed(() => busqueda.value.trim() !== '')
const ETIQUETAS = {
  nombre: 'Nombre',
  slug: 'Slug',
  claveProdServSugerida: 'Clave SAT',
  objetoImpuestoSugerido: 'Objeto de impuesto',
  tasaIvaSugerida: 'Tasa de IVA',
}
</script>

<template>
  <section class="vista categorias">
    <header class="categorias__encabezado">
      <div>
        <h1>Categorías</h1>
        <p class="texto-secundario">
          Agrupan los productos en la tienda y sugieren sus datos del SAT.
        </p>
      </div>
      <Button
        label="Nueva categoría"
        icon="pi pi-plus"
        data-testid="nueva-categoria"
        @click="abrir()"
      />
    </header>

    <ResumenErrores
      :errores="[]"
      :general="lista.general.value"
      :reintentar="lista.reintentar.value ? cargar : undefined"
    />
    <Message
      v-if="avisoAplicado"
      severity="success"
      closable
      data-testid="aviso-aplicado"
      @close="avisoAplicado = ''"
      >{{ avisoAplicado }}</Message
    >

    <IconField class="categorias__buscar">
      <InputIcon class="pi pi-search" />
      <InputText
        v-model="busqueda"
        placeholder="Buscar categoría"
        aria-label="Buscar categoría"
        data-testid="buscar"
      />
    </IconField>

    <p v-if="cargando">Cargando…</p>
    <EstadoVacio
      v-else-if="categorias.length === 0"
      titulo="Aún no hay categorías"
      descripcion="Crea categorías para ordenar tu catálogo y llenar más rápido los datos del SAT."
    />
    <DataTable
      v-else
      :value="filtradas"
      data-key="id"
      :reorderable-rows="!buscando"
      data-testid="tabla-categorias"
      @row-reorder="alReordenar"
    >
      <Column
        v-if="!buscando"
        row-reorder
        header-style="width: 3rem"
        :pt="{ rowReorderIcon: { 'aria-label': 'Arrastrar para ordenar' } }"
      />
      <Column field="nombre" header="Nombre" />
      <Column field="slug" header="Slug" />
      <Column header="SAT sugerido">
        <template #body="{ data }">{{ resumenSat(data) }}</template>
      </Column>
      <Column header="Menú">
        <template #body="{ data }">
          <Tag v-if="data.mostrarEnMenu" value="En el menú" severity="info" />
        </template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag
            :value="data.activa ? 'Activa' : 'Inactiva'"
            :severity="data.activa ? 'success' : 'secondary'"
          />
        </template>
      </Column>
      <Column header="Acciones">
        <template #body="{ data, index }">
          <div class="categorias__acciones">
            <Button
              v-if="!buscando"
              icon="pi pi-arrow-up"
              text
              rounded
              :aria-label="`Subir ${data.nombre}`"
              :disabled="index === 0"
              @click="mover(index, -1)"
            />
            <Button
              v-if="!buscando"
              icon="pi pi-arrow-down"
              text
              rounded
              :aria-label="`Bajar ${data.nombre}`"
              :disabled="index === categorias.length - 1"
              @click="mover(index, 1)"
            />
            <Button
              icon="pi pi-pencil"
              text
              rounded
              :aria-label="`Editar ${data.nombre}`"
              :data-testid="`editar-${data.slug}`"
              @click="abrir(data)"
            />
            <Button
              :label="data.activa ? 'Desactivar' : 'Activar'"
              text
              size="small"
              :data-testid="`estado-${data.slug}`"
              @click="cambiarEstado(data)"
            />
          </div>
        </template>
      </Column>
    </DataTable>

    <Dialog
      v-model:visible="dialogo"
      modal
      :header="editando ? 'Editar categoría' : 'Nueva categoría'"
      class="categorias__dialogo"
    >
      <form class="categorias__form" @submit.prevent="guardar">
        <ResumenErrores
          :errores="form.resumen.value"
          :general="form.general.value"
          :etiquetas="ETIQUETAS"
        />
        <label for="campo-nombre">Nombre</label>
        <InputText
          id="campo-nombre"
          v-model="nombre"
          maxlength="80"
          :invalid="!!form.de('nombre')"
          data-testid="campo-nombre"
        />
        <small v-if="form.de('nombre')" class="campo__error">{{ form.de('nombre') }}</small>

        <label for="campo-slug">Slug (opcional)</label>
        <InputText
          id="campo-slug"
          v-model="slug"
          maxlength="80"
          placeholder="Se genera del nombre"
          :invalid="!!form.de('slug')"
        />
        <small v-if="form.de('slug')" class="campo__error">{{ form.de('slug') }}</small>

        <div class="categorias__interruptor">
          <ToggleSwitch
            v-model="mostrarEnMenu"
            input-id="campo-menu"
            :disabled="!puedeIrAlMenu"
            data-testid="campo-menu"
          />
          <label for="campo-menu">Mostrar en el menú de la tienda</label>
        </div>
        <small v-if="!puedeIrAlMenu" class="texto-secundario"
          >Una categoría inactiva no puede mostrarse en el menú.</small
        >

        <fieldset class="categorias__sat">
          <legend>Datos del SAT sugeridos</legend>
          <p class="texto-secundario">
            Se proponen al crear un producto de esta categoría. Puedes cambiarlos en cada producto.
          </p>
          <label for="campo-clave">Clave de producto o servicio</label>
          <BuscadorSat
            v-model="clave"
            catalogo="prod-serv"
            input-id="campo-clave"
            :invalid="!!form.de('claveProdServSugerida')"
          />
          <small v-if="form.de('claveProdServSugerida')" class="campo__error">{{
            form.de('claveProdServSugerida')
          }}</small>

          <label for="campo-unidad">Unidad de medida</label>
          <Select
            v-model="unidadId"
            input-id="campo-unidad"
            :options="unidadesActivas"
            option-label="nombre"
            option-value="id"
            placeholder="Sin unidad sugerida"
            show-clear
          />

          <label for="campo-objeto">Objeto de impuesto</label>
          <Select
            v-model="objeto"
            input-id="campo-objeto"
            :options="OBJETOS_IMPUESTO"
            option-label="etiqueta"
            option-value="valor"
            placeholder="Sin objeto sugerido"
            show-clear
            data-testid="campo-objeto"
          />

          <label for="campo-tasa">Tasa de IVA</label>
          <Select
            v-model="tasa"
            input-id="campo-tasa"
            :options="TASAS_IVA"
            option-label="etiqueta"
            option-value="valor"
            :disabled="sinTasa"
            data-testid="campo-tasa"
          />
          <small v-if="sinTasa" class="texto-secundario"
            >Con objeto 01 el producto no lleva tasa de IVA.</small
          >
        </fieldset>

        <div class="categorias__botones">
          <Button type="button" label="Volver" severity="secondary" text @click="dialogo = false" />
          <Button
            type="submit"
            label="Guardar"
            :loading="guardando"
            data-testid="guardar-categoria"
          />
        </div>
      </form>
    </Dialog>

    <Dialog
      v-model:visible="aplicar"
      modal
      header="¿Aplicar los datos del SAT a los productos?"
      class="categorias__dialogo"
      data-testid="dialogo-aplicar"
    >
      <p>
        {{ previa?.total }} {{ previa?.total === 1 ? 'producto tiene' : 'productos tienen' }} esta
        categoría como principal y todavía usan los datos anteriores:
      </p>
      <ul data-testid="previa-aplicar">
        <li v-for="linea in textoPrevia" :key="linea">{{ linea }}</li>
      </ul>
      <p class="texto-secundario">
        Solo cambian los productos que conservan el valor anterior; los que editaste a mano se
        quedan como están.
      </p>
      <div class="categorias__botones">
        <Button label="No aplicar" severity="secondary" text @click="aplicar = false" />
        <Button
          :label="`Aplicar a ${previa?.total ?? 0}`"
          :loading="aplicando"
          data-testid="confirmar-aplicar"
          @click="confirmarAplicar"
        />
      </div>
    </Dialog>
  </section>
</template>

<style scoped>
.categorias__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}

.categorias__buscar {
  margin: 1rem 0;
  max-width: 20rem;
}

.categorias__acciones {
  display: flex;
  align-items: center;
  gap: 0.125rem;
}

.categorias__form {
  display: grid;
  gap: 0.5rem;
  min-width: min(28rem, 80vw);
}

.categorias__interruptor {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.categorias__sat {
  display: grid;
  gap: 0.5rem;
  margin: 0.75rem 0 0;
  padding: 0.75rem;
  border: 1px solid var(--p-content-border-color, #d9d5cd);
  border-radius: 0.5rem;
}

.categorias__sat legend {
  font-weight: 600;
  padding: 0 0.25rem;
}

.categorias__sat p {
  margin: 0;
}

.categorias__botones {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
