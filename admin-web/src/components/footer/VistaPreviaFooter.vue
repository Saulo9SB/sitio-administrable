<script setup lang="ts">
import { computed } from 'vue'

import { iconoRed, nombreRed } from './redes'

/**
 * ADM-018: vista previa del footer. Imita PieDePagina.vue del sitio público (PUB-009): solo
 * muestra los campos con valor; logo y frase, contacto (teléfono, WhatsApp, correo, dirección o
 * "Cómo llegar", horario), redes visibles con icono en su orden y la línea "© año titular" con el
 * enlace al aviso de privacidad si lo hay. Sin datos queda solo la línea de copyright.
 */
export interface DatosPreviaFooter {
  tagline: string
  phone: string
  email: string
  address: string
  mapsUrl: string
  whatsappNumber: string
  businessHours: string
  copyrightName: string
  privacyNotice: string
}

const props = defineProps<{
  datos: DatosPreviaFooter
  logo: { url: string; alt: string } | null
  redes: { id: string; network: string; label: string | null; url: string }[]
  /** Titular del © cuando no hay nombre de copyright (el público usa el nombre comercial). */
  nombre: string
  anio?: number
}>()

const limpio = (v: string) => v.trim()
const digitos = (v: string) => v.replace(/\D/g, '')

const d = computed(() => ({
  tagline: limpio(props.datos.tagline),
  phone: digitos(props.datos.phone),
  email: limpio(props.datos.email),
  address: limpio(props.datos.address),
  mapsUrl: limpio(props.datos.mapsUrl),
  whatsapp: digitos(props.datos.whatsappNumber),
  businessHours: limpio(props.datos.businessHours),
  copyrightName: limpio(props.datos.copyrightName),
  aviso: limpio(props.datos.privacyNotice) !== '',
}))

const conContenido = computed(() => {
  const v = d.value
  return Boolean(
    props.logo ||
    v.tagline ||
    v.phone ||
    v.email ||
    v.address ||
    v.mapsUrl ||
    v.whatsapp ||
    v.businessHours ||
    v.aviso ||
    props.redes.length > 0,
  )
})

const anioActual = computed(() => props.anio ?? new Date().getFullYear())
const titular = computed(() => d.value.copyrightName || props.nombre)

/** Mismo formato que el sitio público: "477 123 4567". */
function formatearTelefono(t: string): string {
  return /^\d{10}$/.test(t) ? `${t.slice(0, 3)} ${t.slice(3, 6)} ${t.slice(6)}` : t
}
</script>

<template>
  <footer class="pie-previa" data-testid="previa-footer">
    <div v-if="conContenido" class="pie-previa__contenido" data-testid="previa-contenido">
      <div class="pie-previa__marca">
        <img
          v-if="logo"
          :src="logo.url"
          :alt="logo.alt"
          class="pie-previa__logo"
          data-testid="previa-logo"
        />
        <p v-if="d.tagline" class="pie-previa__frase" data-testid="previa-frase">
          {{ d.tagline }}
        </p>
      </div>

      <ul class="pie-previa__contacto">
        <li v-if="d.phone" data-testid="previa-telefono">
          <i class="pi pi-phone" aria-hidden="true" />{{ formatearTelefono(d.phone) }}
        </li>
        <li v-if="d.whatsapp" data-testid="previa-whatsapp">
          <i class="pi pi-whatsapp" aria-hidden="true" />WhatsApp
        </li>
        <li v-if="d.email" data-testid="previa-correo">
          <i class="pi pi-envelope" aria-hidden="true" />{{ d.email }}
        </li>
        <li v-if="d.address" data-testid="previa-direccion">
          <i class="pi pi-map-marker" aria-hidden="true" />{{ d.address }}
        </li>
        <li v-else-if="d.mapsUrl" data-testid="previa-direccion">
          <i class="pi pi-map-marker" aria-hidden="true" />Cómo llegar
        </li>
        <li v-if="d.businessHours" data-testid="previa-horario">
          <i class="pi pi-clock" aria-hidden="true" />{{ d.businessHours }}
        </li>
      </ul>

      <ul
        v-if="redes.length > 0"
        class="pie-previa__redes"
        aria-label="Redes sociales"
        data-testid="previa-redes"
      >
        <li v-for="red in redes" :key="red.id" :title="nombreRed(red.network, red.label)">
          <i :class="iconoRed(red.network)" aria-hidden="true" />
          <span class="sr-only">{{ nombreRed(red.network, red.label) }}</span>
        </li>
      </ul>
    </div>

    <p class="pie-previa__copy" data-testid="previa-copy">
      © {{ anioActual }} {{ titular }}
      <template v-if="d.aviso">
        · <span class="pie-previa__enlace" data-testid="previa-aviso">Aviso de privacidad</span>
      </template>
    </p>
  </footer>
</template>

<style scoped>
/* Mismos espacios y estructura que PieDePagina.vue del sitio público. */
.pie-previa {
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.75rem;
  background: var(--p-content-hover-background, #fafafa);
  padding-inline: 1.25rem;
}

.pie-previa__contenido {
  display: grid;
  gap: 1.5rem;
  grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr));
  padding-block: 1.5rem;
}

.pie-previa__logo {
  max-height: 3rem;
  width: auto;
}

.pie-previa__frase {
  margin: 0.5rem 0 0;
}

.pie-previa__contacto,
.pie-previa__redes {
  list-style: none;
  margin: 0;
  padding: 0;
}

.pie-previa__contacto li {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  min-height: 2.25rem;
  overflow-wrap: anywhere;
}

.pie-previa__redes {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  align-items: start;
}

.pie-previa__redes li {
  display: grid;
  place-items: center;
  min-width: 2.75rem;
  min-height: 2.75rem;
  color: var(--primary);
  font-size: 1.25rem;
}

.pie-previa__copy {
  margin: 0;
  padding-block: 1rem;
  font-size: 0.875rem;
}

.pie-previa__enlace {
  color: var(--primary);
  text-decoration: underline;
}

.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}
</style>
