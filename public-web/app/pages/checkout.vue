<script setup lang="ts">
import {
  direccionParaPedido,
  evaluarEntrega,
  explicarErrorPedido,
  facturaParaPedido,
  filtrarPorPersona,
  metodosParaEntrega,
  tipoPersonaDeRfc,
  validarFactura,
  textoVencimiento,
  NOMBRE_MAXIMO,
  NOTAS_MAXIMO,
  sinErrores,
  soloDigitos,
  validarContacto,
  validarDireccion,
  type DatosContacto,
  type DatosFactura,
  type OpcionSat,
  type Direccion,
  type Errores,
  type TipoEntrega,
  type ZonaEntrega,
} from '../utils/checkout'
import { formatearPrecio } from '../utils/catalogo'

/**
 * PUB-026: paso 1, Entrega (recoger en mostrador o a domicilio con zona, costo y compra mínima).
 * PUB-027: paso 2, Datos de contacto y, solo a domicilio, dirección con CP → colonia.
 * PUB-029: paso 3, Pago y confirmación con aviso de privacidad y Turnstile.
 * PUB-031: los errores de POST /api/orders se explican y llevan al paso que hay que corregir.
 * PUB-028: casilla "Necesito factura" con datos fiscales; el RFC define el tipo de persona y filtra regímenes.
 * Todo se vuelve a validar en la BD.
 */
useHead({ title: 'Confirmar pedido' })

interface SucursalCheckout {
  id: string
  nombre: string
  direccion?: string | null
  horario?: string | null
  telefono?: string | null
}

const { carrito, subtotal, vaciar } = useCarrito()
const sucursal = useSucursal()
const { data: tienda } = useTienda()
const cerrada = computed(() => tienda.value?.abierta === false)

const paso = ref<1 | 2 | 3>(1)
// Al cambiar de paso, el cliente empieza a leer desde arriba.
watch(paso, () => window.scrollTo({ top: 0 }))
const tipo = ref<TipoEntrega | null>(null)
const zonaId = ref<string>('')
const zonas = ref<ZonaEntrega[]>([])
const cargandoZonas = ref(false)
const errorZonas = ref(false)

const sucursalActual = computed(() => sucursal.actual.value as SucursalCheckout | null)
const zona = computed(() => zonas.value.find((z) => z.id === zonaId.value) ?? null)
const entrega = computed(() => evaluarEntrega(tipo.value, zona.value, subtotal.value))
const total = computed(() => subtotal.value + entrega.value.envio)

async function cargarZonas() {
  const id = carrito.value.sucursalId ?? sucursalActual.value?.id
  if (!id) return
  cargandoZonas.value = true
  errorZonas.value = false
  try {
    zonas.value = await $fetch<ZonaEntrega[]>('/api/delivery-zones', { query: { sucursal: id } })
  } catch {
    zonas.value = []
    errorZonas.value = true
  } finally {
    cargandoZonas.value = false
  }
}

watch(tipo, (t) => {
  if (t === 'domicilio' && zonas.value.length === 0) cargarZonas()
})

const intentoEntrega = ref(false)
function continuarEntrega() {
  intentoEntrega.value = true
  if (entrega.value.valido) paso.value = 2
}

// Paso 2
const contacto = reactive<DatosContacto>({ nombre: '', telefono: '', correo: '', notas: '' })
const direccion = reactive<Direccion>({
  calle: '', numero: '', interior: '', codigoPostal: '', colonia: '', municipio: '', estado: '', referencias: '',
})
const tocados = reactive<Record<string, boolean>>({})
const intentoDatos = ref(false)
const colonias = ref<string[]>([])
const estadoCp = ref<'' | 'buscando' | 'no-encontrado' | 'error'>('')

// "Necesito factura" (PUB-028)
const necesitoFactura = ref(false)
const factura = reactive<DatosFactura>({ rfc: '', razonSocial: '', regimenFiscal: '', usoCfdi: '', codigoPostal: '', correo: '' })
const catalogos = ref<{ regimenes: (OpcionSat & { usos: string[] })[]; usos: OpcionSat[] } | null>(null)
const errorCatalogos = ref(false)
const tipoPersona = computed(() => tipoPersonaDeRfc(factura.rfc))
const regimenes = computed(() => filtrarPorPersona(catalogos.value?.regimenes ?? [], tipoPersona.value))
const usos = computed(() => {
  const r = catalogos.value?.regimenes.find((x) => x.clave === factura.regimenFiscal)
  const lista = filtrarPorPersona(catalogos.value?.usos ?? [], tipoPersona.value)
  return r ? lista.filter((u) => r.usos.includes(u.clave)) : lista
})
watch(regimenes, (l) => {
  if (factura.regimenFiscal && !l.some((r) => r.clave === factura.regimenFiscal)) factura.regimenFiscal = ''
})
watch(usos, (l) => {
  if (factura.usoCfdi && !l.some((u) => u.clave === factura.usoCfdi)) factura.usoCfdi = ''
})
watch(necesitoFactura, async (si) => {
  if (!si) return
  if (!factura.correo) factura.correo = contacto.correo
  if (catalogos.value) return
  errorCatalogos.value = false
  try {
    catalogos.value = await $fetch('/api/sat/fiscal')
  } catch {
    errorCatalogos.value = true
  }
})
const erroresFactura = computed<Errores<DatosFactura>>(() => (necesitoFactura.value ? validarFactura(factura) : {}))
const factErr = (campo: keyof DatosFactura) => visibles.value[`f_${campo}`]

const erroresContacto = computed<Errores<DatosContacto>>(() => validarContacto(contacto))
const erroresDireccion = computed<Errores<Direccion>>(() =>
  tipo.value === 'domicilio' ? validarDireccion(direccion) : {},
)
const visibles = computed<Record<string, string>>(() => {
  const fiscales = Object.fromEntries(Object.entries(erroresFactura.value).map(([k, v]) => [`f_${k}`, v]))
  const todos: Record<string, string | undefined> = { ...erroresContacto.value, ...erroresDireccion.value, ...fiscales }
  return Object.fromEntries(
    Object.entries(todos).filter(([k, v]) => v && (intentoDatos.value || tocados[k])),
  ) as Record<string, string>
})
const errorDe = (campo: string) => visibles.value[campo]

watch(
  () => direccion.codigoPostal,
  async (cp) => {
    const limpio = soloDigitos(cp)
    if (limpio !== cp) direccion.codigoPostal = limpio
    direccion.colonia = ''
    colonias.value = []
    direccion.municipio = ''
    direccion.estado = ''
    estadoCp.value = ''
    if (limpio.length !== 5) return
    estadoCp.value = 'buscando'
    try {
      const r = await $fetch<{ municipio: string; estado: string; colonias: { nombre: string }[] }>(`/api/cp/${limpio}`)
      if (direccion.codigoPostal !== limpio) return
      colonias.value = r.colonias.map((c) => c.nombre)
      direccion.municipio = r.municipio
      direccion.estado = r.estado
      if (colonias.value.length === 1) direccion.colonia = colonias.value[0]!
      estadoCp.value = ''
    } catch (e) {
      estadoCp.value = (e as { statusCode?: number }).statusCode === 404 ? 'no-encontrado' : 'error'
    }
  },
)

function continuarDatos() {
  intentoDatos.value = true
  if (sinErrores(erroresContacto.value) && sinErrores(erroresDireccion.value) && sinErrores(erroresFactura.value)) {
    paso.value = 3
  }
}

// Paso 3: Pago y confirmación (PUB-029)
const { public: { turnstileSiteKey } } = useRuntimeConfig()
const metodos = computed(() => metodosParaEntrega(tienda.value?.metodosPago ?? [], tipo.value))
const metodo = ref('')
const metodoElegido = computed(() => metodos.value.find((m) => m.clave === metodo.value) ?? null)
const aceptaPrivacidad = ref(false)
const tokenTurnstile = ref('')
const turnstileKey = ref(0)
const enviando = ref(false)
const errorPedido = ref<{ mensaje: string; accion: string } | null>(null)

watch(metodos, (lista) => {
  if (!lista.some((m) => m.clave === metodo.value)) metodo.value = lista.length === 1 ? lista[0]!.clave : ''
}, { immediate: true })

const motivoBloqueo = computed(() => {
  if (!metodo.value) return 'Elige un método de pago.'
  if (!aceptaPrivacidad.value) return 'Para confirmar, acepta el aviso de privacidad.'
  if (!tokenTurnstile.value) return 'Espera a que termine la verificación de seguridad.'
  return null
})

/** Lo que se envía a POST /api/orders: sin precios ni totales; los calcula la BD. */
const pedido = computed(() => ({
  sucursal: carrito.value.sucursalId,
  entrega: tipo.value,
  zona: tipo.value === 'domicilio' ? zonaId.value : null,
  metodo: metodo.value,
  nombre: contacto.nombre.trim(),
  telefono: soloDigitos(contacto.telefono),
  correo: contacto.correo.trim() || null,
  notas: contacto.notas.trim() || null,
  direccion: tipo.value === 'domicilio' ? direccionParaPedido(direccion) : null,
  factura: necesitoFactura.value,
  datosFactura: necesitoFactura.value ? facturaParaPedido(factura) : null,
  lineas: carrito.value.lineas.map((l) => ({ slug: l.slug, cantidad: l.cantidad })),
  turnstile: tokenTurnstile.value,
}))

async function confirmar() {
  if (motivoBloqueo.value || enviando.value) return
  enviando.value = true
  errorPedido.value = null
  try {
    const r = await $fetch<{ token: string; urlPago: string | null }>('/api/orders', { method: 'POST', body: pedido.value })
    vaciar()
    if (r.urlPago) await navigateTo(r.urlPago, { external: true })
    else await navigateTo(`/pedido/${r.token}`)
  } catch (e) {
    const err = e as { statusCode?: number; data?: { data?: { code?: string } } }
    errorPedido.value = explicarErrorPedido(err.data?.data?.code, err.statusCode)
    // Cada token de Turnstile sirve una sola vez: se vuelve a pedir.
    tokenTurnstile.value = ''
    turnstileKey.value++
  } finally {
    enviando.value = false
  }
}

function irA(accion: string) {
  errorPedido.value = null
  if (accion === 'carrito') navigateTo('/carrito')
  else if (accion === 'entrega') paso.value = 1
  else if (accion === 'datos') paso.value = 2
}

onMounted(() => sucursal.cargar())
</script>

<template>
  <section class="contenedor pagina checkout">
    <h1>Confirmar pedido</h1>

    <div v-if="!carrito.lineas.length" data-testid="checkout-vacio">
      <p>Tu carrito está vacío.</p>
      <NuxtLink to="/productos">Ver productos</NuxtLink>
    </div>

    <p v-else-if="cerrada" class="checkout__aviso" data-testid="checkout-cerrada">
      La tienda en línea está cerrada{{ tienda?.mensajeCerrada ? `: ${tienda.mensajeCerrada}` : '.' }} Tu carrito se
      guarda para cuando abra.
    </p>

    <template v-else>
      <ol class="checkout__pasos" aria-label="Pasos del pedido">
        <li :aria-current="paso === 1 ? 'step' : undefined">1. Entrega</li>
        <li :aria-current="paso === 2 ? 'step' : undefined">2. Tus datos</li>
        <li :aria-current="paso === 3 ? 'step' : undefined">3. Pago</li>
      </ol>

      <!-- Paso 1: Entrega (PUB-026) -->
      <form v-if="paso === 1" class="checkout__paso" novalidate @submit.prevent="continuarEntrega">
        <fieldset class="checkout__opciones">
          <legend>¿Cómo quieres recibir tu pedido?</legend>
          <label class="checkout__opcion" :class="{ 'checkout__opcion--activa': tipo === 'recoger' }">
            <input v-model="tipo" type="radio" name="entrega" value="recoger" data-testid="entrega-recoger">
            <span class="checkout__opcion-titulo">Recoger en mostrador</span>
            <span class="checkout__opcion-detalle">Sin costo de envío</span>
          </label>
          <label class="checkout__opcion" :class="{ 'checkout__opcion--activa': tipo === 'domicilio' }">
            <input v-model="tipo" type="radio" name="entrega" value="domicilio" data-testid="entrega-domicilio">
            <span class="checkout__opcion-titulo">Entrega a domicilio</span>
            <span class="checkout__opcion-detalle">Costo según tu zona</span>
          </label>
        </fieldset>

        <div v-if="tipo === 'recoger'" class="checkout__detalle" data-testid="detalle-mostrador">
          <p><strong>{{ sucursalActual?.nombre ?? 'Sucursal' }}</strong></p>
          <p v-if="sucursalActual?.direccion">{{ sucursalActual.direccion }}</p>
          <p v-if="sucursalActual?.horario">Horario: {{ sucursalActual.horario }}</p>
        </div>

        <div v-if="tipo === 'domicilio'" class="checkout__detalle">
          <p v-if="cargandoZonas" role="status">Cargando zonas…</p>
          <p v-else-if="errorZonas" role="alert">
            No pudimos cargar las zonas de entrega.
            <button type="button" class="checkout__enlace" @click="cargarZonas">Reintentar</button>
          </p>
          <p v-else-if="!zonas.length" data-testid="sin-zonas">
            Por ahora esta sucursal no tiene entrega a domicilio. Puedes recoger tu pedido en mostrador.
          </p>
          <label v-else class="checkout__campo">
            <span>Zona de entrega</span>
            <select v-model="zonaId" data-testid="zona">
              <option value="" disabled>Elige tu zona</option>
              <option v-for="z in zonas" :key="z.id" :value="z.id">
                {{ z.nombre }} — envío {{ formatearPrecio(z.costo) }}{{ z.minimoCompra > 0 ? `, mínimo ${formatearPrecio(z.minimoCompra)}` : '' }}
              </option>
            </select>
          </label>
        </div>

        <dl class="checkout__resumen">
          <dt>Subtotal</dt><dd>{{ formatearPrecio(subtotal) }}</dd>
          <dt>Envío</dt><dd data-testid="envio">{{ formatearPrecio(entrega.envio) }}</dd>
          <dt>Total estimado</dt><dd><strong>{{ formatearPrecio(total) }}</strong></dd>
        </dl>

        <p
          v-if="entrega.mensaje && (intentoEntrega || entrega.faltante > 0)"
          class="checkout__error"
          role="alert"
          data-testid="error-entrega"
        >
          {{ entrega.mensaje }}
        </p>

        <div class="checkout__acciones">
          <NuxtLink to="/carrito" class="checkout__enlace">Volver al carrito</NuxtLink>
          <button type="submit" class="checkout__continuar" data-testid="continuar-entrega">Continuar</button>
        </div>
      </form>

      <!-- Paso 2: Datos de contacto y dirección (PUB-027) -->
      <form v-else-if="paso === 2" class="checkout__paso" novalidate @submit.prevent="continuarDatos">
        <div v-if="intentoDatos && Object.keys(visibles).length" class="checkout__error" role="alert" data-testid="resumen-errores">
          <p><strong>Revisa estos datos:</strong></p>
          <ul>
            <li v-for="(m, campo) in visibles" :key="campo"><a :href="`#campo-${campo}`">{{ m }}</a></li>
          </ul>
        </div>

        <fieldset>
          <legend>Tus datos</legend>
          <label class="checkout__campo">
            <span>Nombre</span>
            <input
              id="campo-nombre" v-model="contacto.nombre" type="text" autocomplete="name" :maxlength="NOMBRE_MAXIMO"
              :aria-invalid="!!errorDe('nombre')" aria-describedby="error-nombre" @blur="tocados.nombre = true"
            >
            <small v-if="errorDe('nombre')" id="error-nombre" class="checkout__error-campo">{{ errorDe('nombre') }}</small>
          </label>
          <label class="checkout__campo">
            <span>Teléfono (10 dígitos)</span>
            <input
              id="campo-telefono" v-model="contacto.telefono" type="tel" inputmode="numeric" autocomplete="tel-national"
              data-testid="telefono" :aria-invalid="!!errorDe('telefono')" aria-describedby="error-telefono"
              @blur="tocados.telefono = true"
            >
            <small v-if="errorDe('telefono')" id="error-telefono" class="checkout__error-campo" data-testid="error-telefono">
              {{ errorDe('telefono') }}
            </small>
          </label>
          <label class="checkout__campo">
            <span>Correo (opcional)</span>
            <input
              id="campo-correo" v-model="contacto.correo" type="email" autocomplete="email"
              :aria-invalid="!!errorDe('correo')" aria-describedby="error-correo" @blur="tocados.correo = true"
            >
            <small v-if="errorDe('correo')" id="error-correo" class="checkout__error-campo">{{ errorDe('correo') }}</small>
          </label>
          <label class="checkout__campo">
            <span>Nota para la tienda (opcional)</span>
            <textarea
              id="campo-notas" v-model="contacto.notas" rows="3" :maxlength="NOTAS_MAXIMO"
              :aria-invalid="!!errorDe('notas')" @blur="tocados.notas = true"
            />
            <small v-if="errorDe('notas')" class="checkout__error-campo">{{ errorDe('notas') }}</small>
          </label>
        </fieldset>

        <fieldset v-if="tipo === 'domicilio'" data-testid="direccion">
          <legend>Dirección de entrega</legend>
          <label class="checkout__campo">
            <span>Código postal</span>
            <input
              id="campo-codigoPostal" v-model="direccion.codigoPostal" type="text" inputmode="numeric" maxlength="5"
              autocomplete="postal-code" :aria-invalid="!!errorDe('codigoPostal')" @blur="tocados.codigoPostal = true"
            >
            <small v-if="estadoCp === 'buscando'" role="status">Buscando colonias…</small>
            <small v-else-if="estadoCp === 'no-encontrado'" class="checkout__error-campo">No encontramos ese código postal.</small>
            <small v-else-if="estadoCp === 'error'" class="checkout__error-campo">No pudimos buscar el código postal; intenta de nuevo.</small>
            <small v-if="errorDe('codigoPostal')" class="checkout__error-campo">{{ errorDe('codigoPostal') }}</small>
          </label>
          <label class="checkout__campo">
            <span>Colonia</span>
            <select
              id="campo-colonia" v-model="direccion.colonia" :disabled="!colonias.length"
              :aria-invalid="!!errorDe('colonia')" @blur="tocados.colonia = true"
            >
              <option value="" disabled>{{ colonias.length ? 'Elige tu colonia' : 'Primero escribe tu CP' }}</option>
              <option v-for="c in colonias" :key="c" :value="c">{{ c }}</option>
            </select>
            <small v-if="errorDe('colonia')" class="checkout__error-campo">{{ errorDe('colonia') }}</small>
          </label>
          <p v-if="direccion.municipio" class="checkout__nota">{{ direccion.municipio }}, {{ direccion.estado }}</p>
          <label class="checkout__campo">
            <span>Calle</span>
            <input
              id="campo-calle" v-model="direccion.calle" type="text" autocomplete="address-line1"
              :aria-invalid="!!errorDe('calle')" @blur="tocados.calle = true"
            >
            <small v-if="errorDe('calle')" class="checkout__error-campo">{{ errorDe('calle') }}</small>
          </label>
          <div class="checkout__fila">
            <label class="checkout__campo">
              <span>Número exterior</span>
              <input
                id="campo-numero" v-model="direccion.numero" type="text"
                :aria-invalid="!!errorDe('numero')" @blur="tocados.numero = true"
              >
              <small v-if="errorDe('numero')" class="checkout__error-campo">{{ errorDe('numero') }}</small>
            </label>
            <label class="checkout__campo">
              <span>Interior (opcional)</span>
              <input v-model="direccion.interior" type="text">
            </label>
          </div>
          <label class="checkout__campo">
            <span>Referencias (opcional)</span>
            <input v-model="direccion.referencias" type="text" placeholder="Entre calles, color de la casa…">
          </label>
        </fieldset>


        <fieldset data-testid="factura">
          <label class="checkout__casilla">
            <input v-model="necesitoFactura" type="checkbox" data-testid="necesito-factura">
            <span>Necesito factura</span>
          </label>
          <template v-if="necesitoFactura">
            <p v-if="errorCatalogos" class="checkout__error" role="alert">No pudimos cargar los regímenes fiscales; intenta de nuevo más tarde.</p>
            <label class="checkout__campo">
              <span>RFC</span>
              <input
                id="campo-f_rfc" v-model="factura.rfc" type="text" autocapitalize="characters" maxlength="15" data-testid="rfc"
                :aria-invalid="!!factErr('rfc')" @blur="tocados.f_rfc = true"
              >
              <small v-if="factErr('rfc')" class="checkout__error-campo" data-testid="error-rfc">{{ factErr('rfc') }}</small>
              <small v-else-if="tipoPersona" class="checkout__nota">Persona {{ tipoPersona === 'moral' ? 'moral' : 'física' }}</small>
            </label>
            <label class="checkout__campo">
              <span>Nombre o razón social</span>
              <input
                id="campo-f_razonSocial" v-model="factura.razonSocial" type="text" maxlength="300"
                :aria-invalid="!!factErr('razonSocial')" @blur="tocados.f_razonSocial = true"
              >
              <small v-if="factErr('razonSocial')" class="checkout__error-campo">{{ factErr('razonSocial') }}</small>
            </label>
            <label class="checkout__campo">
              <span>Régimen fiscal</span>
              <select
                id="campo-f_regimenFiscal" v-model="factura.regimenFiscal" data-testid="regimen"
                :aria-invalid="!!factErr('regimenFiscal')" @blur="tocados.f_regimenFiscal = true"
              >
                <option value="" disabled>Elige el régimen</option>
                <option v-for="r in regimenes" :key="r.clave" :value="r.clave">{{ r.clave }} — {{ r.descripcion }}</option>
              </select>
              <small v-if="factErr('regimenFiscal')" class="checkout__error-campo">{{ factErr('regimenFiscal') }}</small>
            </label>
            <label class="checkout__campo">
              <span>Uso del CFDI</span>
              <select
                id="campo-f_usoCfdi" v-model="factura.usoCfdi"
                :aria-invalid="!!factErr('usoCfdi')" @blur="tocados.f_usoCfdi = true"
              >
                <option value="" disabled>Elige el uso</option>
                <option v-for="u in usos" :key="u.clave" :value="u.clave">{{ u.clave }} — {{ u.descripcion }}</option>
              </select>
              <small v-if="factErr('usoCfdi')" class="checkout__error-campo">{{ factErr('usoCfdi') }}</small>
            </label>
            <div class="checkout__fila">
              <label class="checkout__campo">
                <span>Código postal fiscal</span>
                <input
                  id="campo-f_codigoPostal" v-model="factura.codigoPostal" type="text" inputmode="numeric" maxlength="5"
                  :aria-invalid="!!factErr('codigoPostal')" @blur="tocados.f_codigoPostal = true"
                >
                <small v-if="factErr('codigoPostal')" class="checkout__error-campo">{{ factErr('codigoPostal') }}</small>
              </label>
              <label class="checkout__campo">
                <span>Correo para la factura</span>
                <input
                  id="campo-f_correo" v-model="factura.correo" type="email"
                  :aria-invalid="!!factErr('correo')" @blur="tocados.f_correo = true"
                >
                <small v-if="factErr('correo')" class="checkout__error-campo">{{ factErr('correo') }}</small>
              </label>
            </div>
          </template>
        </fieldset>

        <div class="checkout__acciones">
          <button type="button" class="checkout__enlace" @click="paso = 1">Volver a Entrega</button>
          <button type="submit" class="checkout__continuar" data-testid="continuar-datos">Continuar</button>
        </div>
      </form>

      <!-- Paso 3: Pago y confirmación (PUB-029) -->
      <form v-else class="checkout__paso" novalidate data-testid="paso-pago" @submit.prevent="confirmar">
        <fieldset class="checkout__opciones">
          <legend>¿Cómo quieres pagar?</legend>
          <p v-if="!metodos.length">No hay métodos de pago disponibles para esta forma de entrega.</p>
          <label
            v-for="m in metodos" :key="m.clave" class="checkout__opcion"
            :class="{ 'checkout__opcion--activa': metodo === m.clave }"
          >
            <input v-model="metodo" type="radio" name="metodo" :value="m.clave" :data-testid="`metodo-${m.clave}`">
            <span class="checkout__opcion-titulo">{{ m.nombre }}</span>
            <span v-if="textoVencimiento(m.vencimientoMinutos)" class="checkout__opcion-detalle">
              {{ textoVencimiento(m.vencimientoMinutos) }}
            </span>
          </label>
        </fieldset>

        <div class="checkout__detalle" data-testid="resumen-pedido">
          <p><strong>{{ tipo === 'domicilio' ? `Entrega a domicilio — ${zona?.nombre ?? ''}` : `Recoger en ${sucursalActual?.nombre ?? 'mostrador'}` }}</strong></p>
          <p>{{ contacto.nombre }} · {{ soloDigitos(contacto.telefono) }}</p>
          <ul class="checkout__lineas">
            <li v-for="l in carrito.lineas" :key="l.slug">
              {{ l.cantidad }} {{ l.unidad.abreviatura }} · {{ l.nombre }} — {{ formatearPrecio(l.precio * l.cantidad) }}
            </li>
          </ul>
        </div>
        <dl class="checkout__resumen">
          <dt>Subtotal</dt><dd>{{ formatearPrecio(subtotal) }}</dd>
          <dt>Envío</dt><dd>{{ formatearPrecio(entrega.envio) }}</dd>
          <dt>Total</dt><dd data-testid="total"><strong>{{ formatearPrecio(total) }}</strong></dd>
        </dl>
        <p class="checkout__nota">El total final lo confirma la tienda al registrar tu pedido con los precios vigentes.</p>
        <p v-if="metodoElegido?.clave === 'tarjeta'" class="checkout__nota">
          Después de confirmar podrás pagar con tarjeta desde la página de tu pedido.
        </p>

        <label class="checkout__casilla">
          <input v-model="aceptaPrivacidad" type="checkbox" data-testid="privacidad">
          <span>He leído y acepto el <NuxtLink to="/aviso-de-privacidad" target="_blank">aviso de privacidad</NuxtLink>.</span>
        </label>

        <ClientOnly>
          <TurnstileWidget
            v-if="turnstileSiteKey" :key="turnstileKey" :site-key="turnstileSiteKey"
            @token="(t: string) => (tokenTurnstile = t)" @expirado="tokenTurnstile = ''"
          />
          <p v-else class="checkout__error" role="alert">La verificación de seguridad no está configurada.</p>
        </ClientOnly>

        <div v-if="errorPedido" class="checkout__error" role="alert" data-testid="error-pedido">
          <p>{{ errorPedido.mensaje }}</p>
          <button v-if="errorPedido.accion === 'carrito'" type="button" class="checkout__enlace" @click="irA('carrito')">Ir al carrito</button>
          <button v-else-if="errorPedido.accion === 'entrega'" type="button" class="checkout__enlace" @click="irA('entrega')">Cambiar la entrega</button>
          <button v-else-if="errorPedido.accion === 'datos'" type="button" class="checkout__enlace" @click="irA('datos')">Revisar mis datos</button>
        </div>

        <p v-if="motivoBloqueo" id="motivo-bloqueo" class="checkout__nota" data-testid="motivo-bloqueo">{{ motivoBloqueo }}</p>
        <div class="checkout__acciones">
          <button type="button" class="checkout__enlace" @click="paso = 2">Volver a tus datos</button>
          <button
            type="submit" class="checkout__continuar" :disabled="!!motivoBloqueo || enviando"
            :aria-describedby="motivoBloqueo ? 'motivo-bloqueo' : undefined" data-testid="confirmar"
          >
            {{ enviando ? 'Enviando…' : 'Confirmar pedido' }}
          </button>
        </div>
      </form>
    </template>
  </section>
</template>

<style scoped>
.checkout__pasos {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-4);
  margin: 0 0 var(--space-6);
  padding: 0;
  list-style: none;
  color: var(--text-muted);
}
.checkout__pasos [aria-current='step'] {
  color: var(--text);
  font-weight: 600;
}
.checkout__paso {
  display: grid;
  gap: var(--space-4);
  max-width: 40rem;
}
fieldset {
  display: grid;
  gap: var(--space-3);
  margin: 0;
  padding: 0;
  border: 0;
}
legend {
  margin-bottom: var(--space-2);
  font-weight: 600;
  font-size: 1.125rem;
}
.checkout__opciones {
  grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
}
.checkout__opcion {
  display: grid;
  gap: var(--space-1);
  padding: var(--space-4);
  border: 2px solid var(--border);
  border-radius: var(--radius-md);
  cursor: pointer;
}
.checkout__opcion input {
  justify-self: start;
}
.checkout__opcion--activa {
  border-color: var(--primary);
}
.checkout__opcion-titulo {
  font-weight: 600;
  font-size: 1.125rem;
}
.checkout__opcion-detalle,
.checkout__nota {
  color: var(--text-muted);
}
.checkout__detalle p {
  margin: 0 0 var(--space-1);
}
.checkout__campo {
  display: grid;
  gap: var(--space-1);
  min-width: 0;
}
.checkout__campo input,
.checkout__campo select,
.checkout__campo textarea {
  min-height: var(--size-control);
  padding: 0 var(--space-3);
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  font: inherit;
  width: 100%;
  box-sizing: border-box;
}
.checkout__campo textarea {
  padding-block: var(--space-2);
}
.checkout__campo [aria-invalid='true'] {
  border-color: var(--danger);
}
.checkout__fila {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
  gap: var(--space-3);
}
.checkout__resumen {
  display: grid;
  grid-template-columns: auto auto;
  justify-content: space-between;
  gap: var(--space-1) var(--space-4);
  margin: 0;
}
.checkout__resumen dd {
  margin: 0;
  text-align: right;
}
.checkout__error,
.checkout__error-campo {
  color: var(--danger-text);
}
.checkout__error ul {
  margin: var(--space-1) 0 0;
}
.checkout__aviso {
  padding: var(--space-3);
  border-radius: var(--radius-sm);
  background: var(--surface-sunken);
}
.checkout__acciones {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--space-3);
}
.checkout__continuar {
  min-height: var(--size-control);
  padding: 0 var(--space-6);
  border: 0;
  border-radius: var(--radius-sm);
  background: var(--primary);
  color: var(--on-primary);
  font: inherit;
  font-weight: 600;
  cursor: pointer;
}
.checkout__continuar:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}
.checkout__casilla {
  display: flex;
  gap: var(--space-2);
  align-items: flex-start;
}
.checkout__lineas {
  margin: var(--space-2) 0 0;
  padding-left: var(--space-4);
}
.checkout__enlace {
  min-height: var(--size-touch);
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--primary);
  text-decoration: underline;
  font: inherit;
  cursor: pointer;
}
</style>
