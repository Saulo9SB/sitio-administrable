<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import Message from 'primevue/message'
import Password from 'primevue/password'

import { useErroresFormulario } from '@/api/formulario'
import { reglaContrasena } from '@/auth/contrasena'
import ResumenErrores from '@/components/comunes/ResumenErrores.vue'
import { useSessionStore } from '@/stores/session'

/**
 * ADM-003 / SEC-003: cambio de contraseña. Obligatorio con contraseña temporal: la API no deja hacer
 * nada más hasta cambiarla. La regla (10+ caracteres con letras y números) se revisa aquí y en la API.
 */
const session = useSessionStore()
const router = useRouter()
const errores = useErroresFormulario()

const actual = ref('')
const nueva = ref('')
const confirmar = ref('')
const enviando = ref(false)
const obligatorio = computed(() => session.usuario?.debeCambiarContrasena ?? false)

async function guardar() {
  errores.limpiar()
  if (!actual.value) errores.fijar('actual', 'Escribe tu contraseña actual.')
  const regla = reglaContrasena(nueva.value)
  if (regla) errores.fijar('nueva', regla)
  else if (nueva.value !== confirmar.value)
    errores.fijar('confirmar', 'Las contraseñas no coinciden.')
  if (errores.hayErrores.value) return

  enviando.value = true
  try {
    await session.cambiarContrasena(actual.value, nueva.value)
    await router.push('/')
  } catch (e) {
    errores.capturar(e)
  } finally {
    enviando.value = false
  }
}

const etiquetas = {
  actual: 'Contraseña actual',
  nueva: 'Nueva contraseña',
  confirmar: 'Confirmación',
}
</script>

<template>
  <main class="cambio">
    <form class="cambio__tarjeta" novalidate @submit.prevent="guardar">
      <h1>Cambia tu contraseña</h1>
      <Message v-if="obligatorio" severity="info">
        Tu contraseña es temporal. Elige una nueva para continuar.
      </Message>

      <ResumenErrores
        :errores="errores.resumen.value"
        :general="errores.general.value"
        :etiquetas="etiquetas"
      />

      <label for="campo-actual">Contraseña actual</label>
      <Password
        v-model="actual"
        input-id="campo-actual"
        :feedback="false"
        toggle-mask
        autocomplete="current-password"
        :invalid="!!errores.de('actual')"
      />
      <small v-if="errores.de('actual')" class="campo__error">{{ errores.de('actual') }}</small>

      <label for="campo-nueva">Nueva contraseña</label>
      <Password
        v-model="nueva"
        input-id="campo-nueva"
        :feedback="false"
        toggle-mask
        autocomplete="new-password"
        :invalid="!!errores.de('nueva')"
      />
      <small class="texto-secundario">Al menos 10 caracteres, con letras y números.</small>
      <small v-if="errores.de('nueva')" class="campo__error">{{ errores.de('nueva') }}</small>

      <label for="campo-confirmar">Confirma la nueva contraseña</label>
      <Password
        v-model="confirmar"
        input-id="campo-confirmar"
        :feedback="false"
        toggle-mask
        autocomplete="new-password"
        :invalid="!!errores.de('confirmar')"
      />
      <small v-if="errores.de('confirmar')" class="campo__error">{{
        errores.de('confirmar')
      }}</small>

      <Button
        type="submit"
        label="Guardar contraseña"
        :loading="enviando"
        data-testid="guardar-contrasena"
      />
    </form>
  </main>
</template>

<style scoped>
.cambio {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: 1rem;
}

.cambio__tarjeta {
  width: min(26rem, 100%);
  display: grid;
  gap: 0.5rem;
  padding: 1.5rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.75rem;
  background: var(--p-content-background);
}

.cambio__tarjeta :deep(.p-password),
.cambio__tarjeta :deep(.p-password input) {
  width: 100%;
}

.campo__error {
  color: var(--p-red-600, #b3261e);
}
</style>
