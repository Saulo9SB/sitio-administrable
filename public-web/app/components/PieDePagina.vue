<script setup lang="ts">
import { computed } from 'vue'
import { Clock, Facebook, Globe, Instagram, Linkedin, Mail, MapPin, MessageCircle, Phone, Twitter, Youtube } from 'lucide-vue-next'
import {
  enlaceCorreo,
  enlaceTelefono,
  enlaceWhatsapp,
  footerConContenido,
  formatearTelefono,
  type FooterPagina,
} from '../utils/pagina'
import { urlImagen } from '../utils/imagenes'

/**
 * Footer dinámico (PUB-009): solo muestra los campos con valor; teléfono con tel:, correo con
 * mailto:, WhatsApp con wa.me y su mensaje; redes con icono en su orden; © con el año actual.
 * Sin datos, queda solo la línea de copyright (nunca un bloque vacío).
 */
const props = defineProps<{ footer: FooterPagina | null; nombre: string; origen: string; anio?: number }>()

const ICONOS = { facebook: Facebook, instagram: Instagram, youtube: Youtube, linkedin: Linkedin, x: Twitter } as const
const NOMBRES: Record<string, string> = {
  facebook: 'Facebook', instagram: 'Instagram', tiktok: 'TikTok', youtube: 'YouTube', linkedin: 'LinkedIn', x: 'X',
}

const f = computed(() => props.footer)
const conContenido = computed(() => footerConContenido(f.value))
const anioActual = computed(() => props.anio ?? new Date().getFullYear())
const titular = computed(() => f.value?.copyrightName || props.nombre)

const icono = (red: string) => ICONOS[red as keyof typeof ICONOS] ?? Globe
const nombreRed = (red: string, label: string | null) => label || NOMBRES[red] || red
</script>

<template>
  <footer class="pie">
    <div v-if="conContenido && f" class="pie__contenido contenedor" data-testid="pie-contenido">
      <div class="pie__marca">
        <img v-if="f.logo" :src="urlImagen(origen, f.logo.key, 400)" :alt="f.logo.alt" class="pie__logo" loading="lazy">
        <p v-if="f.tagline" class="pie__frase">{{ f.tagline }}</p>
      </div>

      <ul class="pie__contacto">
        <li v-if="f.phone">
          <Phone :size="18" aria-hidden="true" />
          <a :href="enlaceTelefono(f.phone)">{{ formatearTelefono(f.phone) }}</a>
        </li>
        <li v-if="f.whatsapp">
          <MessageCircle :size="18" aria-hidden="true" />
          <a :href="enlaceWhatsapp(f.whatsapp.number, f.whatsapp.message)" target="_blank" rel="noopener">WhatsApp</a>
        </li>
        <li v-if="f.email">
          <Mail :size="18" aria-hidden="true" />
          <a :href="enlaceCorreo(f.email)">{{ f.email }}</a>
        </li>
        <li v-if="f.address">
          <MapPin :size="18" aria-hidden="true" />
          <a v-if="f.mapsUrl" :href="f.mapsUrl" target="_blank" rel="noopener">{{ f.address }}</a>
          <span v-else>{{ f.address }}</span>
        </li>
        <li v-else-if="f.mapsUrl">
          <MapPin :size="18" aria-hidden="true" />
          <a :href="f.mapsUrl" target="_blank" rel="noopener">Cómo llegar</a>
        </li>
        <li v-if="f.businessHours">
          <Clock :size="18" aria-hidden="true" />
          <span>{{ f.businessHours }}</span>
        </li>
      </ul>

      <ul v-if="f.socialLinks.length > 0" class="pie__redes" aria-label="Redes sociales">
        <li v-for="red in f.socialLinks" :key="red.url">
          <a :href="red.url" target="_blank" rel="noopener" :aria-label="nombreRed(red.network, red.label)">
            <component :is="icono(red.network)" :size="22" aria-hidden="true" />
          </a>
        </li>
      </ul>
    </div>

    <p class="pie__copy contenedor">
      © {{ anioActual }} {{ titular }}
      <template v-if="f?.hasPrivacyNotice"> · <a href="/aviso-de-privacidad">Aviso de privacidad</a></template>
    </p>
  </footer>
</template>

<style scoped>
.pie {
  margin-top: 3rem;
  border-top: 1px solid var(--border, #e4e4e7);
  background: var(--surface-muted, #fafafa);
}

.pie__contenido {
  display: grid;
  gap: 1.5rem;
  grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
  padding-block: 2rem;
}

.pie__logo {
  max-height: 3rem;
  width: auto;
}

.pie__frase {
  margin: 0.5rem 0 0;
}

.pie__contacto,
.pie__redes {
  list-style: none;
  margin: 0;
  padding: 0;
}

.pie__contacto li {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  min-height: 44px;
  overflow-wrap: anywhere;
}

.pie__redes {
  display: flex;
  gap: 0.5rem;
  align-items: start;
}

.pie__redes a {
  display: grid;
  place-items: center;
  min-width: 44px;
  min-height: 44px;
  color: var(--primary);
}

.pie__copy {
  margin: 0;
  padding-block: 1rem;
  font-size: 0.875rem;
}
</style>
