<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'

/**
 * Widget de Cloudflare Turnstile (INT-006). Carga el script de Cloudflare solo en la página que lo
 * usa y emite el token; el servidor lo verifica con `verificarTurnstile`. Modo "managed": la mayoría
 * de las personas no ve ningún reto.
 */
const props = defineProps<{ siteKey: string }>()
const emit = defineEmits<{ token: [valor: string]; expirado: [] }>()

const contenedor = ref<HTMLElement>()
let widgetId: string | undefined

interface Turnstile {
  render: (el: HTMLElement, opciones: Record<string, unknown>) => string
  remove: (id: string) => void
}

declare global {
  interface Window {
    turnstile?: Turnstile
  }
}

const SCRIPT = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit'

function cargarScript(): Promise<Turnstile> {
  if (window.turnstile) return Promise.resolve(window.turnstile)
  return new Promise((resolve, reject) => {
    const script = document.createElement('script')
    script.src = SCRIPT
    script.async = true
    script.onload = () => (window.turnstile ? resolve(window.turnstile) : reject(new Error('Turnstile no cargó')))
    script.onerror = () => reject(new Error('Turnstile no cargó'))
    document.head.appendChild(script)
  })
}

onMounted(async () => {
  const turnstile = await cargarScript()
  if (!contenedor.value) return
  widgetId = turnstile.render(contenedor.value, {
    sitekey: props.siteKey,
    language: 'es',
    callback: (token: string) => emit('token', token),
    'expired-callback': () => emit('expirado'),
  })
})

onBeforeUnmount(() => {
  if (widgetId && window.turnstile) window.turnstile.remove(widgetId)
})
</script>

<template>
  <div ref="contenedor" class="turnstile" aria-label="Verificación de seguridad" />
</template>
