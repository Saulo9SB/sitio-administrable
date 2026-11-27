<script setup lang="ts">
import {
  direccionParaPedido,
  evaluarEntrega,
  NOMBRE_MAXIMO,
  NOTAS_MAXIMO,
  sinErrores,
  soloDigitos,
  validarContacto,
  validarDireccion,
  type DatosContacto,
  type Direccion,
  type Errores,
  type TipoEntrega,
  type ZonaEntrega,
} from '../utils/checkout'
import { formatearPrecio } from '../utils/catalogo'

/**
 * PUB-026: paso 1, Entrega (recoger en mostrador o a domicilio con zona, costo y compra mínima).
 * PUB-027: paso 2, Datos de contacto y, solo a domicilio, dirección con CP → colonia.
 * Los pasos de pago y confirmación llegan con PUB-028/PUB-029. Todo se vuelve a validar en la BD.
 */
useHead({ title: 'Confirmar pedido' })

interface SucursalCheckout {
  id: string
  nombre: string
  direccion?: string | null
  horario?: string | null
  telefono?: string | null
}

const { carrito, subtotal } = useCarrito()
const sucursal = useSucursal()
const { data: tienda } = useTienda()
const cerrada = computed(() => tienda.value?.abierta === false)

const paso = ref<1 | 2 | 3>(1)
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

const erroresContacto = computed<Errores<DatosContacto>>(() => validarContacto(contacto))
const erroresDireccion = computed<Errores<Direccion>>(() =>
  tipo.value === 'domicilio' ? validarDireccion(direccion) : {},
)
const visibles = computed<Record<string, string>>(() => {
  const todos: Record<string, string | undefined> = { ...erroresContacto.value, ...erroresDireccion.value }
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
  if (sinErrores(erroresContacto.value) && sinErrores(erroresDireccion.value)) paso.value = 3
}

/** Lo que el paso de confirmación enviará a POST /api/orders (PUB-029/PUB-030). */
const borrador = computed(() => ({
  sucursal: carrito.value.sucursalId,
  entrega: tipo.value,
  zona: tipo.value === 'domicilio' ? zonaId.value : null,
  nombre: contacto.nombre.trim(),
  telefono: soloDigitos(contacto.telefono),
  correo: contacto.correo.trim() || null,
  notas: contacto.notas.trim() || null,
  direccion: tipo.value === 'domicilio' ? direccionParaPedido(direccion) : null,
}))
defineExpose({ borrador })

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

        <div class="checkout__acciones">
          <button type="button" class="checkout__enlace" @click="paso = 1">Volver a Entrega</button>
          <button type="submit" class="checkout__continuar" data-testid="continuar-datos">Continuar</button>
        </div>
      </form>

      <!-- Paso 3 y 4: Pago y Confirmación llegan con PUB-028/PUB-029 -->
      <div v-else class="checkout__paso" data-testid="paso-pago">
        <p>Muy pronto podrás elegir el método de pago y confirmar tu pedido desde aquí. Tus datos quedan capturados.</p>
        <button type="button" class="checkout__enlace" @click="paso = 2">Volver a tus datos</button>
      </div>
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
}
.checkout__campo input,
.checkout__campo select,
.checkout__campo textarea {
  min-height: var(--size-control);
  padding: 0 var(--space-3);
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  font: inherit;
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
