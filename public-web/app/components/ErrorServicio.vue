<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { CloudOff, Mail, MessageCircle, Phone } from 'lucide-vue-next'
import { CLAVE_CONTACTO, enlaceCorreo, enlaceTelefono, enlaceWhatsapp, formatearTelefono, type ContactoGuardado } from '../utils/pagina'

/**
 * Error amable cuando la API no responde (PUB-012): nunca una pantalla en blanco. Ofrece reintentar
 * y, si el navegador guardó el contacto en una visita anterior, cómo comunicarse con el negocio.
 */
const emit = defineEmits<{ reintentar: [] }>()

const contacto = ref<ContactoGuardado | null>(null)
const reintentando = ref(false)

onMounted(() => {
  try {
    const guardado = localStorage.getItem(CLAVE_CONTACTO)
    contacto.value = guardado ? (JSON.parse(guardado) as ContactoGuardado) : null
  } catch {
    contacto.value = null
  }
})

function reintentar() {
  reintentando.value = true
  emit('reintentar')
  setTimeout(() => (reintentando.value = false), 1500)
}
</script>

<template>
  <section class="error-servicio contenedor" role="alert" data-testid="error-servicio">
    <CloudOff :size="48" aria-hidden="true" />
    <h1>No pudimos cargar la página</h1>
    <p>Puede ser un problema momentáneo. Intenta de nuevo en unos segundos.</p>
    <button type="button" class="error-servicio__boton" :disabled="reintentando" data-testid="reintentar" @click="reintentar">
      {{ reintentando ? 'Reintentando…' : 'Reintentar' }}
    </button>

    <div v-if="contacto && (contacto.phone || contacto.whatsapp || contacto.email)" class="error-servicio__contacto" data-testid="contacto-cache">
      <p>Mientras tanto, puedes comunicarte con nosotros:</p>
      <ul>
        <li v-if="contacto.phone">
          <Phone :size="18" aria-hidden="true" />
          <a :href="enlaceTelefono(contacto.phone)">{{ formatearTelefono(contacto.phone) }}</a>
        </li>
        <li v-if="contacto.whatsapp">
          <MessageCircle :size="18" aria-hidden="true" />
          <a :href="enlaceWhatsapp(contacto.whatsapp)" target="_blank" rel="noopener">WhatsApp</a>
        </li>
        <li v-if="contacto.email">
          <Mail :size="18" aria-hidden="true" />
          <a :href="enlaceCorreo(contacto.email)">{{ contacto.email }}</a>
        </li>
      </ul>
    </div>
  </section>
</template>

<style scoped>
.error-servicio {
  display: grid;
  justify-items: center;
  gap: 0.75rem;
  padding-block: 4rem;
  text-align: center;
}

.error-servicio h1 {
  margin: 0;
}

.error-servicio__boton {
  min-height: 44px;
  padding: 0.5rem 1.25rem;
  border: 0;
  border-radius: var(--radius-md, 0.5rem);
  background: var(--primary);
  color: var(--on-primary);
  font: inherit;
  cursor: pointer;
}

.error-servicio__contacto ul {
  list-style: none;
  padding: 0;
  display: grid;
  gap: 0.5rem;
}

.error-servicio__contacto li {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 0.5rem;
}
</style>
