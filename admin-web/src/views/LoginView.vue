<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Password from 'primevue/password'

import { ApiError } from '@/api/http'
import { MfaRequerido, useSessionStore } from '@/stores/session'

/**
 * ADM-003: inicio de sesión. Cualquier falla muestra el mismo mensaje (la API no revela si el correo
 * existe). Si el usuario tiene MFA, pide el código de 6 dígitos. Con contraseña temporal, lleva a
 * la pantalla de cambio.
 */
const session = useSessionStore()
const router = useRouter()
const route = useRoute()

const correo = ref('')
const contrasena = ref('')
const codigo = ref('')
const pideCodigo = ref(false)
const error = ref('')
const enviando = ref(false)

async function entrar() {
  error.value = ''
  if (!correo.value.trim() || !contrasena.value) {
    error.value = 'Escribe tu correo y tu contraseña.'
    return
  }

  enviando.value = true
  try {
    const sesion = await session.entrar(
      correo.value.trim(),
      contrasena.value,
      pideCodigo.value ? codigo.value : undefined,
    )
    if (sesion.debeCambiarContrasena) {
      await router.push({ name: 'cambiar-contrasena' })
    } else {
      const desde =
        typeof route.query.desde === 'string' && route.query.desde.startsWith('/')
          ? route.query.desde
          : '/'
      await router.push(desde)
    }
  } catch (e) {
    if (e instanceof MfaRequerido) {
      pideCodigo.value = true
      error.value = pideCodigo.value && codigo.value ? 'El código no es correcto.' : ''
    } else if (e instanceof ApiError && e.tipo === 'red') {
      error.value = e.message
    } else if (e instanceof ApiError && e.status === 429) {
      error.value = 'Demasiados intentos. Espera un minuto y vuelve a intentarlo.'
    } else {
      error.value =
        'Correo o contraseña incorrectos. Si fallaste varias veces, la cuenta se bloquea 15 minutos: espera y vuelve a intentarlo.'
    }
  } finally {
    enviando.value = false
  }
}
</script>

<template>
  <main class="login">
    <form class="login__tarjeta" novalidate @submit.prevent="entrar">
      <h1>Administración</h1>
      <p class="texto-secundario">Inicia sesión para continuar.</p>

      <Message v-if="error" severity="error" role="alert" data-testid="error-login">{{
        error
      }}</Message>

      <label for="login-correo">Correo</label>
      <InputText
        id="login-correo"
        v-model="correo"
        type="email"
        autocomplete="username"
        data-testid="correo"
      />

      <label for="login-contrasena">Contraseña</label>
      <Password
        v-model="contrasena"
        input-id="login-contrasena"
        :feedback="false"
        toggle-mask
        autocomplete="current-password"
      />

      <template v-if="pideCodigo">
        <label for="login-codigo">Código de verificación</label>
        <InputText
          id="login-codigo"
          v-model="codigo"
          inputmode="numeric"
          autocomplete="one-time-code"
          maxlength="8"
          data-testid="codigo"
        />
        <small class="texto-secundario"
          >Escribe el código de 6 dígitos de tu app de autenticación.</small
        >
      </template>

      <Button type="submit" label="Entrar" :loading="enviando" data-testid="entrar" />
    </form>
  </main>
</template>

<style scoped>
.login {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: 1rem;
}

.login__tarjeta {
  width: min(24rem, 100%);
  display: grid;
  gap: 0.5rem;
  padding: 1.5rem;
  border: 1px solid var(--p-content-border-color);
  border-radius: 0.75rem;
  background: var(--p-content-background);
}

.login__tarjeta h1 {
  margin: 0;
}

.login__tarjeta :deep(.p-password),
.login__tarjeta :deep(.p-password input) {
  width: 100%;
}
</style>
