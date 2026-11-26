<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import {
  onBeforeRouteLeave,
  RouterLink,
  useRoute,
  useRouter,
  type RouteLocationNormalized,
} from 'vue-router'
import Button from 'primevue/button'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import MultiSelect from 'primevue/multiselect'
import Select from 'primevue/select'
import Textarea from 'primevue/textarea'
import ToggleSwitch from 'primevue/toggleswitch'

import { ApiError, api } from '@/api/http'
import { useErroresFormulario } from '@/api/formulario'
import BuscadorSat, { type OpcionSat } from '@/components/catalogos/BuscadorSat.vue'
import ConfirmarAccion from '@/components/comunes/ConfirmarAccion.vue'
import EstadoBadge from '@/components/comunes/EstadoBadge.vue'
import EstadoVacio from '@/components/comunes/EstadoVacio.vue'
import ModificadoPor from '@/components/comunes/ModificadoPor.vue'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import GaleriaProducto from '@/components/productos/GaleriaProducto.vue'
import {
  codigoBarrasValido,
  desglosarPrecio,
  FALTANTES,
  LIMITES_PRODUCTO,
  OBJETOS_IMPUESTO,
  TASAS_IVA,
  tasaATexto,
  textoATasa,
  type ImagenProducto,
  type ProductoDetalle,
} from '@/components/productos/tipos'
import type { UnidadMedida } from './UnidadesMedidaView.vue'

/**
 * ADM-023: formulario completo del producto (API-033, doc 06 §3) y su ciclo de vida.
 * - Todos los campos editables: precio con IVA incluido y su desglose informativo, categorías con
 *   una principal (D-53), marcas en orden (D-54), unidad, datos SAT y código de barras.
 * - Al elegir la categoría principal se copian sus datos SAT sugeridos a los campos vacíos (RF-PR05).
 * - Guardar (PUT) muestra los errores de la API junto a cada campo (400 y 409 por código).
 * - Publicar (API-034) guarda antes los cambios pendientes; un 409 `producto_incompleto` muestra la
 *   lista de faltantes con su nombre legible y un enlace que lleva el foco al campo.
 * - Desactivar, reactivar y descartar el borrador (API-035), con confirmación.
 * ADM-024: la galería de imágenes va al final (GaleriaProducto).
 */
interface Categoria {
  id: string
  nombre: string
  activa: boolean
  claveProdServSugerida: string | null
  unidadMedidaSugeridaId: string | null
  objetoImpuestoSugerido: string | null
  tasaIvaSugerida: number | null
}

interface Marca {
  id: string
  nombre: string
  activa: boolean
}

interface Datos {
  nombre: string
  slug: string
  codigoBarras: string
  descripcionCorta: string
  descripcion: string
  precio: number | null
  clave: OpcionSat | null
  unidadMedidaId: string | null
  objetoImpuesto: string | null
  tasaIva: string
  venderEnLinea: boolean
  categoriaIds: string[]
  categoriaPrincipalId: string | null
  marcaIds: string[]
}

const route = useRoute()
const router = useRouter()
const id = computed(() => String(route.params.id))

const producto = ref<ProductoDetalle>()
const cargando = ref(true)
const noExiste = ref(false)
const carga = useErroresFormulario()
const form = useErroresFormulario()
const acciones = useErroresFormulario()
const exito = ref('')

const categorias = ref<Categoria[]>([])
const marcas = ref<Marca[]>([])
const unidades = ref<UnidadMedida[]>([])

const datos = ref<Datos>(vacio())
const guardado = ref('')

function vacio(): Datos {
  return {
    nombre: '',
    slug: '',
    codigoBarras: '',
    descripcionCorta: '',
    descripcion: '',
    precio: null,
    clave: null,
    unidadMedidaId: null,
    objetoImpuesto: null,
    tasaIva: 'exento',
    venderEnLinea: true,
    categoriaIds: [],
    categoriaPrincipalId: null,
    marcaIds: [],
  }
}

function datosDe(p: ProductoDetalle): Datos {
  return {
    nombre: p.nombre,
    slug: p.slug,
    codigoBarras: p.codigoBarras ?? '',
    descripcionCorta: p.descripcionCorta ?? '',
    descripcion: p.descripcion ?? '',
    precio: p.precio,
    clave: p.claveProdServ ? { clave: p.claveProdServ, descripcion: '' } : null,
    unidadMedidaId: p.unidadMedidaId,
    objetoImpuesto: p.objetoImpuesto,
    tasaIva: tasaATexto(p.tasaIva),
    venderEnLinea: p.venderEnLinea,
    categoriaIds: p.categorias.map((c) => c.id),
    categoriaPrincipalId: p.categorias.find((c) => c.esPrincipal)?.id ?? null,
    marcaIds: [...p.marcas].sort((a, b) => a.orden - b.orden).map((m) => m.id),
  }
}

const nulo = (v: string) => v.trim() || null

/** Cuerpo de PUT /products/{id} (API-033). */
function cuerpo(d: Datos) {
  return {
    nombre: d.nombre.trim(),
    slug: nulo(d.slug),
    codigoBarras: nulo(d.codigoBarras),
    descripcionCorta: nulo(d.descripcionCorta),
    descripcion: nulo(d.descripcion),
    precio: d.precio,
    claveProdServ: d.clave?.clave ?? null,
    unidadMedidaId: d.unidadMedidaId,
    objetoImpuesto: d.objetoImpuesto,
    tasaIva: d.objetoImpuesto === '01' ? null : textoATasa(d.tasaIva),
    venderEnLinea: d.venderEnLinea,
    categoriaIds: d.categoriaIds,
    categoriaPrincipalId: d.categoriaPrincipalId,
    marcaIds: d.marcaIds,
  }
}

const sucio = computed(
  () => !!producto.value && JSON.stringify(cuerpo(datos.value)) !== guardado.value,
)

function restablecer(p: ProductoDetalle) {
  producto.value = p
  datos.value = datosDe(p)
  guardado.value = JSON.stringify(cuerpo(datos.value))
  if (p.claveProdServ) void describirClave(p.claveProdServ)
}

/** La API solo da la clave SAT; su descripción se busca en el catálogo (API-008). */
async function describirClave(clave: string) {
  try {
    const opciones = await api<OpcionSat[]>(
      `/catalogos/sat/prod-serv?q=${encodeURIComponent(clave)}`,
    )
    const opcion = opciones.find((o) => o.clave === clave)
    if (opcion && datos.value.clave?.clave === clave) datos.value.clave = opcion
  } catch {
    // Sin descripción se muestra solo la clave.
  }
}

async function cargar() {
  cargando.value = true
  noExiste.value = false
  carga.limpiar()
  limpiarAvisos()
  try {
    const [p, cats, mars, unis] = await Promise.all([
      api<ProductoDetalle>(`/products/${id.value}`),
      api<Categoria[]>('/categories'),
      api<Marca[]>('/marcas'),
      api<UnidadMedida[]>('/unidades-medida'),
    ])
    categorias.value = cats
    marcas.value = mars
    unidades.value = unis
    restablecer(p)
  } catch (e) {
    if (e instanceof ApiError && e.tipo === 'no-encontrado') noExiste.value = true
    else carga.capturar(e)
  } finally {
    cargando.value = false
  }
}

// ---- Opciones de los selectores: activas, más las que el producto ya tiene aunque estén inactivas.
const opcionesCategorias = computed(() =>
  categorias.value
    .filter((c) => c.activa || datos.value.categoriaIds.includes(c.id))
    .map((c) => ({ id: c.id, nombre: c.activa ? c.nombre : `${c.nombre} (inactiva)` })),
)
const opcionesPrincipal = computed(() =>
  opcionesCategorias.value.filter((c) => datos.value.categoriaIds.includes(c.id)),
)
const opcionesMarcas = computed(() =>
  marcas.value
    .filter((m) => m.activa || datos.value.marcaIds.includes(m.id))
    .map((m) => ({ id: m.id, nombre: m.activa ? m.nombre : `${m.nombre} (inactiva)` })),
)
const opcionesUnidades = computed(() =>
  unidades.value
    .filter((u) => u.activa || u.id === datos.value.unidadMedidaId)
    .map((u) => ({
      id: u.id,
      nombre: `${u.nombre} (${u.abreviatura}) · SAT ${u.claveUnidadSat}${u.activa ? '' : ' · inactiva'}`,
    })),
)

// ---- Categorías y sugerencias SAT (D-38: solo se llenan los campos vacíos)
const principal = computed(() =>
  categorias.value.find((c) => c.id === datos.value.categoriaPrincipalId),
)
const sugerenciaCopiada = ref('')

const sugerenciaPrincipal = computed(() => {
  const c = principal.value
  if (!c) return ''
  const partes: string[] = []
  if (c.claveProdServSugerida) partes.push(`clave ${c.claveProdServSugerida}`)
  const unidad = unidades.value.find((u) => u.id === c.unidadMedidaSugeridaId)
  if (unidad) partes.push(`unidad ${unidad.nombre}`)
  if (c.objetoImpuestoSugerido) partes.push(`objeto de impuesto ${c.objetoImpuestoSugerido}`)
  if (c.tasaIvaSugerida !== null)
    partes.push(`IVA ${TASAS_IVA.find((t) => t.valor === tasaATexto(c.tasaIvaSugerida))?.etiqueta}`)
  return partes.length
    ? `La categoría principal «${c.nombre}» sugiere: ${partes.join(', ')}.`
    : `La categoría principal «${c.nombre}» no tiene datos SAT sugeridos.`
})

function cambiarCategorias(ids: string[]) {
  datos.value.categoriaIds = ids
  if (datos.value.categoriaPrincipalId && !ids.includes(datos.value.categoriaPrincipalId))
    datos.value.categoriaPrincipalId = null
  // Con una sola categoría (o sin principal elegida), la primera queda como principal.
  if (!datos.value.categoriaPrincipalId && ids.length > 0) fijarPrincipal(ids[0]!)
}

function fijarPrincipal(categoriaId: string | null) {
  const anterior = datos.value.categoriaPrincipalId
  datos.value.categoriaPrincipalId = categoriaId
  sugerenciaCopiada.value = ''
  if (!categoriaId || categoriaId === anterior) return
  const c = categorias.value.find((x) => x.id === categoriaId)
  if (c) aplicarSugerencias(c)
}

function aplicarSugerencias(c: Categoria) {
  const d = datos.value
  const copiados: string[] = []
  if (!d.clave && c.claveProdServSugerida) {
    d.clave = { clave: c.claveProdServSugerida, descripcion: '' }
    void describirClave(c.claveProdServSugerida)
    copiados.push('clave producto/servicio')
  }
  if (!d.unidadMedidaId && c.unidadMedidaSugeridaId) {
    d.unidadMedidaId = c.unidadMedidaSugeridaId
    copiados.push('unidad de medida')
  }
  if (!d.objetoImpuesto && c.objetoImpuestoSugerido) {
    d.objetoImpuesto = c.objetoImpuestoSugerido
    copiados.push('objeto de impuesto')
  }
  if (d.tasaIva === 'exento' && d.objetoImpuesto !== '01' && c.tasaIvaSugerida !== null) {
    d.tasaIva = tasaATexto(c.tasaIvaSugerida)
    copiados.push('tasa de IVA')
  }
  if (copiados.length)
    sugerenciaCopiada.value = `Copiamos de «${c.nombre}» a los campos vacíos: ${copiados.join(', ')}. Puedes cambiarlos.`
}

// Objeto de impuesto 01 no lleva tasa de IVA.
watch(
  () => datos.value.objetoImpuesto,
  (objeto) => {
    if (objeto === '01') datos.value.tasaIva = 'exento'
  },
)

// ---- Precio con IVA y su desglose informativo (RN-PR07)
const moneda = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })
const desglose = computed(() => {
  const precio = datos.value.precio
  if (!precio || precio <= 0) return ''
  const tasa = datos.value.objetoImpuesto === '01' ? null : textoATasa(datos.value.tasaIva)
  if (tasa === null) return 'Sin IVA (exento o no objeto de impuesto): el precio no lleva IVA.'
  const { sinIva, iva } = desglosarPrecio(precio, tasa)
  return `Precio sin IVA ${moneda.format(sinIva)} + IVA ${tasa * 100} % ${moneda.format(iva)} = ${moneda.format(precio)}`
})

// ---- Faltantes para publicar (API-034)
const faltantes = ref<string[]>([])
const tituloFaltantes = ref('')
const faltaEn = computed(
  () => new Set(faltantes.value.map((f) => FALTANTES[f]?.campo).filter(Boolean)),
)

/** Error junto al campo: el de la API o, si impide publicar, el aviso de que falta. */
function errorDe(campo: string): string | undefined {
  return form.de(campo) ?? (faltaEn.value.has(campo) ? 'Falta para publicar.' : undefined)
}

function mostrarFaltantes(e: ApiError, titulo: string) {
  faltantes.value = (e.cuerpo?.faltantes as string[] | undefined) ?? []
  tituloFaltantes.value = titulo
  void nextTick(() => document.getElementById('lista-faltantes')?.focus())
}

/** Lleva el foco al campo del faltante (la principal se elige después de las categorías). */
function irA(campo: string) {
  const destino =
    campo === 'categoriaPrincipalId' && datos.value.categoriaIds.length === 0
      ? 'categoriaIds'
      : campo
  const el = document.getElementById(`campo-${destino}`)
  el?.scrollIntoView?.({ block: 'center' })
  el?.focus()
}

function limpiarAvisos() {
  form.limpiar()
  acciones.limpiar()
  exito.value = ''
  faltantes.value = []
}

// ---- Guardar
function validarLocal(): boolean {
  const d = datos.value
  const nombre = d.nombre.trim()
  if (!nombre) form.fijar('nombre', 'Escribe el nombre del producto.')
  else if (nombre.length > LIMITES_PRODUCTO.nombre)
    form.fijar('nombre', `Hasta ${LIMITES_PRODUCTO.nombre} caracteres.`)
  const codigo = d.codigoBarras.trim()
  if (codigo && !codigoBarrasValido(codigo))
    form.fijar(
      'codigoBarras',
      'Debe ser EAN-8, UPC-A o EAN-13 (8, 12 o 13 dígitos) con dígito verificador válido.',
    )
  if (d.precio !== null && !(d.precio > 0)) form.fijar('precio', 'Debe ser mayor que 0.')
  if (d.categoriaIds.length === 0) form.fijar('categoriaIds', 'Elige al menos una categoría.')
  else if (!d.categoriaPrincipalId)
    form.fijar('categoriaPrincipalId', 'Elige la categoría principal.')
  return !form.hayErrores.value
}

const CAMPO_POR_CODIGO: Record<string, string> = {
  nombre_duplicado: 'nombre',
  codigo_barras_duplicado: 'codigoBarras',
  producto_slug_duplicado: 'slug',
  producto_sin_categoria_activa: 'categoriaPrincipalId',
}

const guardando = ref(false)

/** Devuelve `true` si se guardó. */
async function guardar(): Promise<boolean> {
  limpiarAvisos()
  if (!validarLocal()) return false
  guardando.value = true
  try {
    const r = await api<ProductoDetalle>(`/products/${id.value}`, {
      method: 'PUT',
      body: cuerpo(datos.value),
    })
    restablecer(r)
    exito.value = 'Guardamos los cambios.'
    return true
  } catch (e) {
    const campo = e instanceof ApiError && e.code ? CAMPO_POR_CODIGO[e.code] : undefined
    if (campo) form.fijar(campo, (e as ApiError).message)
    else if (e instanceof ApiError && e.code === 'producto_incompleto')
      mostrarFaltantes(e, `${e.message} Le falta:`)
    else form.capturar(e)
    return false
  } finally {
    guardando.value = false
  }
}

// ---- Publicar, reactivar, desactivar y descartar (API-034/035)
const procesando = ref(false)

async function cambiarEstado(accion: 'publish' | 'activate' | 'deactivate') {
  if (accion !== 'deactivate' && sucio.value && !(await guardar())) return
  limpiarAvisos()
  procesando.value = true
  try {
    const r = await api<ProductoDetalle>(`/products/${id.value}/${accion}`, { method: 'POST' })
    restablecer(r)
    exito.value =
      accion === 'deactivate'
        ? 'Desactivamos el producto: ya no se ve en la tienda ni se puede vender.'
        : 'Publicamos el producto: ya se ve en la tienda.'
  } catch (e) {
    if (e instanceof ApiError && e.code === 'producto_incompleto')
      mostrarFaltantes(e, `No se puede publicar «${producto.value?.nombre ?? ''}». Le falta:`)
    else acciones.capturar(e)
  } finally {
    procesando.value = false
    confirmarDesactivar.value = false
  }
}

const confirmarDesactivar = ref(false)
const confirmarDescartar = ref(false)

async function descartar() {
  limpiarAvisos()
  procesando.value = true
  try {
    await api(`/products/${id.value}`, { method: 'DELETE' })
    salirSinPreguntar = true
    await router.push({ name: 'productos' })
  } catch (e) {
    acciones.capturar(e)
  } finally {
    procesando.value = false
    confirmarDescartar.value = false
  }
}

function alCambiarImagenes(imagenes: ImagenProducto[]) {
  if (producto.value) producto.value = { ...producto.value, imagenes }
}

// ---- Salir con cambios sin guardar pide confirmación.
const confirmarSalida = ref(false)
let destinoSalida: RouteLocationNormalized | undefined
let salirSinPreguntar = false
onBeforeRouteLeave((to) => {
  if (!sucio.value || salirSinPreguntar) return true
  destinoSalida = to
  confirmarSalida.value = true
  return false
})
function salir() {
  salirSinPreguntar = true
  confirmarSalida.value = false
  if (destinoSalida) void router.push(destinoSalida.fullPath)
}

const etiquetas = {
  nombre: 'Nombre',
  slug: 'Slug',
  codigoBarras: 'Código de barras',
  descripcionCorta: 'Descripción corta',
  descripcion: 'Descripción',
  precio: 'Precio con IVA',
  claveProdServ: 'Clave producto/servicio SAT',
  unidadMedidaId: 'Unidad de medida',
  objetoImpuesto: 'Objeto de impuesto',
  tasaIva: 'Tasa de IVA',
  categoriaIds: 'Categorías',
  categoriaPrincipalId: 'Categoría principal',
  marcaIds: 'Marcas',
}

// Al final: carga en cuanto todo el estado de arriba existe (y otra vez si cambia el id).
watch(id, cargar, { immediate: true })
</script>

<template>
  <section class="vista producto">
    <RouterLink :to="{ name: 'productos' }" class="producto__volver">
      <i class="pi pi-arrow-left" aria-hidden="true" /> Productos
    </RouterLink>

    <p v-if="cargando">Cargando…</p>
    <EstadoVacio
      v-else-if="noExiste"
      titulo="Este producto no existe"
      descripcion="Quizá se descartó. Vuelve a la lista de productos."
      icono="pi-search"
    />
    <ResumenErrores
      v-else-if="!producto"
      :errores="[]"
      :general="carga.general.value"
      :reintentar="carga.reintentar.value ? cargar : undefined"
    />

    <template v-else>
      <header class="producto__encabezado">
        <div>
          <h1>{{ producto.nombre }}</h1>
          <p class="producto__meta">
            <span class="texto-secundario" data-testid="sku">SKU {{ producto.sku }}</span>
            <EstadoBadge tipo="producto" :estado="producto.estado" data-testid="estado" />
          </p>
          <ModificadoPor :modificado="producto.modificado" />
        </div>
        <div class="producto__acciones">
          <Button
            v-if="producto.estado === 'borrador'"
            label="Publicar"
            icon="pi pi-eye"
            :loading="procesando"
            data-testid="publicar"
            @click="cambiarEstado('publish')"
          />
          <Button
            v-if="producto.estado === 'inactivo'"
            label="Reactivar"
            icon="pi pi-eye"
            :loading="procesando"
            data-testid="activar"
            @click="cambiarEstado('activate')"
          />
          <Button
            v-if="producto.estado === 'publicado'"
            label="Desactivar"
            icon="pi pi-eye-slash"
            severity="secondary"
            data-testid="desactivar"
            @click="confirmarDesactivar = true"
          />
          <Button
            v-if="producto.estado === 'borrador'"
            label="Descartar borrador"
            icon="pi pi-trash"
            severity="danger"
            text
            data-testid="descartar"
            @click="confirmarDescartar = true"
          />
        </div>
      </header>
      <p v-if="producto.estado === 'borrador' && sucio" class="texto-secundario">
        Al publicar se guardan antes los cambios pendientes.
      </p>

      <div
        v-if="faltantes.length > 0"
        id="lista-faltantes"
        class="faltantes"
        role="alert"
        tabindex="-1"
        data-testid="faltantes"
      >
        <p class="faltantes__titulo">{{ tituloFaltantes }}</p>
        <ul>
          <li v-for="f in faltantes" :key="f" :data-testid="`faltante-${f}`">
            <i class="pi pi-times-circle" aria-hidden="true" />
            <a
              v-if="FALTANTES[f]"
              :href="`#campo-${FALTANTES[f]!.campo}`"
              @click.prevent="irA(FALTANTES[f]!.campo)"
              >{{ FALTANTES[f]!.etiqueta }}</a
            >
            <span v-else>{{ f }}</span>
            <span v-if="FALTANTES[f]?.ayuda" class="texto-secundario">
              ({{ FALTANTES[f]!.ayuda }})</span
            >
          </li>
        </ul>
      </div>

      <Message
        v-if="acciones.general.value"
        severity="error"
        role="alert"
        data-testid="error-acciones"
      >
        {{ acciones.general.value }}
      </Message>
      <Message v-if="exito" severity="success" data-testid="exito">{{ exito }}</Message>

      <form class="producto__form" novalidate @submit.prevent="guardar">
        <ResumenErrores
          :errores="form.resumen.value"
          :general="form.general.value"
          :reintentar="form.reintentar.value"
          :etiquetas="etiquetas"
        />

        <fieldset class="bloque">
          <legend>General</legend>
          <div class="campo">
            <label for="campo-nombre">Nombre <span class="requerido">*</span></label>
            <InputText
              id="campo-nombre"
              v-model="datos.nombre"
              :maxlength="LIMITES_PRODUCTO.nombre"
              :invalid="!!errorDe('nombre')"
              data-testid="campo-nombre"
            />
            <small v-if="errorDe('nombre')" class="campo__error" data-testid="error-nombre">{{
              errorDe('nombre')
            }}</small>
          </div>
          <div class="campo">
            <label for="campo-slug">Slug (dirección en la tienda)</label>
            <InputText
              id="campo-slug"
              v-model="datos.slug"
              :maxlength="LIMITES_PRODUCTO.slug"
              :invalid="!!errorDe('slug')"
              data-testid="campo-slug"
            />
            <small v-if="errorDe('slug')" class="campo__error" data-testid="error-slug">{{
              errorDe('slug')
            }}</small>
          </div>
          <div class="campo">
            <label for="campo-codigoBarras">Código de barras</label>
            <InputText
              id="campo-codigoBarras"
              v-model="datos.codigoBarras"
              inputmode="numeric"
              maxlength="14"
              :invalid="!!errorDe('codigoBarras')"
              placeholder="EAN-13, EAN-8 o UPC-A"
              data-testid="campo-codigoBarras"
            />
            <small
              v-if="errorDe('codigoBarras')"
              class="campo__error"
              data-testid="error-codigoBarras"
              >{{ errorDe('codigoBarras') }}</small
            >
          </div>
          <div class="campo">
            <label for="campo-descripcionCorta">Descripción corta</label>
            <Textarea
              id="campo-descripcionCorta"
              v-model="datos.descripcionCorta"
              :maxlength="LIMITES_PRODUCTO.descripcionCorta"
              rows="2"
              :invalid="!!errorDe('descripcionCorta')"
              aria-describedby="contador-descripcionCorta"
              data-testid="campo-descripcionCorta"
            />
            <small
              id="contador-descripcionCorta"
              class="texto-secundario"
              data-testid="contador-descripcionCorta"
              >{{ datos.descripcionCorta.length }}/{{ LIMITES_PRODUCTO.descripcionCorta }} · Se
              muestra en la cuadrícula de la tienda.</small
            >
            <small v-if="errorDe('descripcionCorta')" class="campo__error">{{
              errorDe('descripcionCorta')
            }}</small>
          </div>
          <div class="campo">
            <label for="campo-descripcion">Descripción</label>
            <Textarea
              id="campo-descripcion"
              v-model="datos.descripcion"
              :maxlength="LIMITES_PRODUCTO.descripcion"
              rows="5"
              :invalid="!!errorDe('descripcion')"
              aria-describedby="contador-descripcion"
              data-testid="campo-descripcion"
            />
            <small
              id="contador-descripcion"
              class="texto-secundario"
              data-testid="contador-descripcion"
              >{{ datos.descripcion.length }}/{{ LIMITES_PRODUCTO.descripcion }} · Se muestra en el
              detalle del producto.</small
            >
            <small v-if="errorDe('descripcion')" class="campo__error">{{
              errorDe('descripcion')
            }}</small>
          </div>
          <div class="campo campo--switch">
            <label for="campo-venderEnLinea">Vender en línea</label>
            <ToggleSwitch
              v-model="datos.venderEnLinea"
              input-id="campo-venderEnLinea"
              data-testid="campo-venderEnLinea"
            />
          </div>
        </fieldset>

        <fieldset class="bloque">
          <legend>Precio</legend>
          <div class="campo">
            <label for="campo-precio">Precio con IVA incluido</label>
            <InputNumber
              v-model="datos.precio"
              input-id="campo-precio"
              mode="currency"
              currency="MXN"
              locale="es-MX"
              :min="0"
              :invalid="!!errorDe('precio')"
              aria-describedby="desglose-precio"
              data-testid="campo-precio"
            />
            <small id="desglose-precio" class="texto-secundario" data-testid="desglose">{{
              desglose || 'Captúralo como lo ve el cliente; el desglose es informativo.'
            }}</small>
            <small v-if="errorDe('precio')" class="campo__error" data-testid="error-precio">{{
              errorDe('precio')
            }}</small>
          </div>
        </fieldset>

        <fieldset class="bloque">
          <legend>Clasificación</legend>
          <div class="campo">
            <label for="campo-categoriaIds">Categorías <span class="requerido">*</span></label>
            <MultiSelect
              :model-value="datos.categoriaIds"
              :options="opcionesCategorias"
              option-label="nombre"
              option-value="id"
              input-id="campo-categoriaIds"
              display="chip"
              filter
              placeholder="Elige una o más categorías"
              :invalid="!!errorDe('categoriaIds')"
              data-testid="campo-categoriaIds"
              @update:model-value="cambiarCategorias"
            />
            <small
              v-if="errorDe('categoriaIds')"
              class="campo__error"
              data-testid="error-categoriaIds"
              >{{ errorDe('categoriaIds') }}</small
            >
          </div>
          <div class="campo">
            <label for="campo-categoriaPrincipalId"
              >Categoría principal <span class="requerido">*</span></label
            >
            <Select
              :model-value="datos.categoriaPrincipalId"
              :options="opcionesPrincipal"
              option-label="nombre"
              option-value="id"
              input-id="campo-categoriaPrincipalId"
              :disabled="opcionesPrincipal.length === 0"
              placeholder="Elige primero las categorías"
              :invalid="!!errorDe('categoriaPrincipalId')"
              data-testid="campo-categoriaPrincipalId"
              @update:model-value="fijarPrincipal"
            />
            <small class="texto-secundario"
              >Sugiere los datos SAT y es la que se usa en la tienda.</small
            >
            <small
              v-if="errorDe('categoriaPrincipalId')"
              class="campo__error"
              data-testid="error-categoriaPrincipalId"
              >{{ errorDe('categoriaPrincipalId') }}</small
            >
          </div>
          <div class="campo">
            <label for="campo-marcaIds">Marcas</label>
            <MultiSelect
              v-model="datos.marcaIds"
              :options="opcionesMarcas"
              option-label="nombre"
              option-value="id"
              input-id="campo-marcaIds"
              display="chip"
              filter
              placeholder="Sin marca"
              :invalid="!!errorDe('marcaIds')"
              data-testid="campo-marcaIds"
            />
            <small class="texto-secundario"
              >En el orden en que las eliges; la primera se muestra en la tarjeta.</small
            >
            <small v-if="errorDe('marcaIds')" class="campo__error">{{ errorDe('marcaIds') }}</small>
          </div>
        </fieldset>

        <fieldset class="bloque">
          <legend>Datos SAT</legend>
          <p v-if="sugerenciaPrincipal" class="texto-secundario" data-testid="sugerencia">
            {{ sugerenciaPrincipal }}
          </p>
          <Message
            v-if="sugerenciaCopiada"
            severity="info"
            size="small"
            data-testid="sugerencia-copiada"
            >{{ sugerenciaCopiada }}</Message
          >
          <div class="campo">
            <label for="campo-claveProdServ">Clave producto/servicio</label>
            <BuscadorSat
              v-model="datos.clave"
              catalogo="prod-serv"
              input-id="campo-claveProdServ"
              :invalid="!!errorDe('claveProdServ')"
            />
            <small
              v-if="errorDe('claveProdServ')"
              class="campo__error"
              data-testid="error-claveProdServ"
              >{{ errorDe('claveProdServ') }}</small
            >
          </div>
          <div class="campo">
            <label for="campo-unidadMedidaId">Unidad de medida</label>
            <Select
              v-model="datos.unidadMedidaId"
              :options="opcionesUnidades"
              option-label="nombre"
              option-value="id"
              input-id="campo-unidadMedidaId"
              filter
              show-clear
              placeholder="Elige la unidad"
              :invalid="!!errorDe('unidadMedidaId')"
              data-testid="campo-unidadMedidaId"
            />
            <small
              v-if="errorDe('unidadMedidaId')"
              class="campo__error"
              data-testid="error-unidadMedidaId"
              >{{ errorDe('unidadMedidaId') }}</small
            >
          </div>
          <div class="campo">
            <label for="campo-objetoImpuesto">Objeto de impuesto</label>
            <Select
              v-model="datos.objetoImpuesto"
              :options="OBJETOS_IMPUESTO"
              option-label="etiqueta"
              option-value="valor"
              input-id="campo-objetoImpuesto"
              show-clear
              placeholder="Elige el objeto de impuesto"
              :invalid="!!errorDe('objetoImpuesto')"
              data-testid="campo-objetoImpuesto"
            />
            <small
              v-if="errorDe('objetoImpuesto')"
              class="campo__error"
              data-testid="error-objetoImpuesto"
              >{{ errorDe('objetoImpuesto') }}</small
            >
          </div>
          <div class="campo">
            <label for="campo-tasaIva">Tasa de IVA</label>
            <Select
              v-model="datos.tasaIva"
              :options="TASAS_IVA"
              option-label="etiqueta"
              option-value="valor"
              input-id="campo-tasaIva"
              :disabled="datos.objetoImpuesto === '01'"
              :invalid="!!errorDe('tasaIva')"
              data-testid="campo-tasaIva"
            />
            <small v-if="datos.objetoImpuesto === '01'" class="texto-secundario"
              >Con objeto de impuesto 01 no lleva IVA.</small
            >
            <small v-if="errorDe('tasaIva')" class="campo__error" data-testid="error-tasaIva">{{
              errorDe('tasaIva')
            }}</small>
          </div>
        </fieldset>

        <div class="producto__botones">
          <Button
            type="submit"
            label="Guardar"
            icon="pi pi-save"
            :loading="guardando"
            data-testid="guardar"
          />
        </div>
      </form>

      <GaleriaProducto
        class="producto__galeria"
        :class="{ 'producto__galeria--falta': faltaEn.has('imagenes') }"
        :producto-id="producto.id"
        :imagenes="producto.imagenes"
        @imagenes="alCambiarImagenes"
      />
    </template>

    <ConfirmarAccion
      v-model:visible="confirmarDesactivar"
      :titulo="`¿Desactivar ${producto?.nombre ?? 'el producto'}?`"
      mensaje="Dejará de verse en la tienda y no se podrá vender. Puedes reactivarlo después."
      accion="Desactivar producto"
      :procesando="procesando"
      @confirmar="cambiarEstado('deactivate')"
    />
    <ConfirmarAccion
      v-model:visible="confirmarDescartar"
      :titulo="`¿Descartar el borrador ${producto?.nombre ?? ''}?`"
      mensaje="Se eliminará el producto con sus imágenes. No se puede deshacer."
      accion="Descartar borrador"
      :procesando="procesando"
      @confirmar="descartar"
    />
    <ConfirmarAccion
      v-model:visible="confirmarSalida"
      titulo="¿Salir sin guardar?"
      mensaje="Tienes cambios sin guardar en el producto; se perderán."
      accion="Salir sin guardar"
      @confirmar="salir"
    />
  </section>
</template>

<style scoped>
.producto {
  display: grid;
  gap: 1rem;
  max-width: 52rem;
}

.producto__volver {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
  width: fit-content;
}

.producto__encabezado {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
  flex-wrap: wrap;
}

.producto__encabezado h1 {
  margin: 0;
}

.producto__meta {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  margin: 0.25rem 0 0;
}

.producto__acciones,
.producto__botones {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
}

.producto__botones {
  justify-content: flex-end;
}

.producto__form {
  display: grid;
  gap: 1rem;
}

.bloque {
  display: grid;
  gap: 0.75rem;
  margin: 0;
  padding: 1rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.75rem;
}

.bloque legend {
  font-weight: 600;
  padding: 0 0.25rem;
}

.campo {
  display: grid;
  gap: 0.25rem;
}

.campo--switch {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.faltantes {
  padding: 0.75rem 1rem;
  border: 1px solid var(--warning-text, #8a5a00);
  border-radius: 0.75rem;
  background: var(--warning-soft, #fff4e0);
}

.faltantes__titulo {
  margin: 0 0 0.25rem;
  font-weight: 600;
}

.faltantes ul {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.25rem;
}

.faltantes .pi {
  color: var(--danger-text, #b3261e);
  margin-right: 0.375rem;
}

.producto__galeria--falta {
  outline: 2px solid var(--p-red-600, #b3261e);
  outline-offset: 0.5rem;
  border-radius: 0.75rem;
}

.campo__error,
.requerido {
  color: var(--p-red-600, #b3261e);
}
</style>
