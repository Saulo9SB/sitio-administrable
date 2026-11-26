<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import QRCode from 'qrcode'

import { api, ApiError } from '@/api/http'
import { useSessionStore } from '@/stores/session'

/**
 * ADM-004: verificación en dos pasos (TOTP). Muestra el código QR para la app de autenticación
 * (y la clave para capturarla a mano), verifica el primer código y entrega los códigos de
 * recuperación. Un código incorrecto muestra el error sin borrar lo escrito.
 */
const session = useSessionStore()
const router = useRouter()

const paso = ref<'inicio' | 'escanear' | 'listo'>('inicio')
const qr = ref('')
const clave = ref('')
const codigo = ref('')
const error = ref('')
const recuperacion = ref<string[]>([])
const cargando = ref(false)

async function enrolar() {
  error.value = ''
  cargando.value = true
  try {
    const r = await api<{ claveCompartida: string; uriOtpauth: string }>('/auth/mfa/enrolar', {
      method: 'POST',
      body: {},
    })
    clave.value = r.claveCompartida
    // SVG: no necesita canvas.
    const svg = await QRCode.toString(r.uriOtpauth, { type: 'svg', margin: 1, width: 220 })
    qr.value = `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
    paso.value = 'escanear'
  } catch (e) {
    error.value = e instanceof ApiError ? e.message : 'No se pudo iniciar la configuración.'
  } finally {
    cargando.value = false
  }
}

async function verificar() {
  error.value = ''
  if (!/^\d{6}$/.test(codigo.value.replace(/\s/g, ''))) {
    error.value = 'Escribe los 6 dígitos que muestra tu app.'
    return
  }
  cargando.value = true
  try {
    const r = await api<{ codigosRecuperacion: string[] }>('/auth/mfa/verificar', {
      method: 'POST',
      body: { codigo: codigo.value.replace(/\s/g, '') },
    })
    recuperacion.value = r.codigosRecuperacion
    if (session.usuario) session.usuario.mfaHabilitado = true
    paso.value = 'listo'
  } catch (e) {
    // El código se queda en el campo para corregirlo.
    error.value =
      e instanceof ApiError && e.campos.codigo ? e.campos.codigo[0]! : 'El código no es correcto.'
  } finally {
    cargando.value = false
  }
}
</script>

<template>
  <section class="vista mfa">
    <h1>Verificación en dos pasos</h1>
    <Message v-if="error" severity="error" role="alert" data-testid="error-mfa">{{
      error
    }}</Message>

    <template v-if="paso === 'inicio'">
      <p v-if="session.usuario?.mfaHabilitado">
        Tu cuenta ya tiene la verificación en dos pasos activa.
      </p>
      <template v-else>
        <p>
          Además de tu contraseña, al entrar se te pedirá un código de tu teléfono (Google
          Authenticator, Microsoft Authenticator u otra app compatible).
        </p>
        <p class="texto-secundario" data-testid="mfa-opcional">
          Es opcional, pero protege tu cuenta si alguien llega a conocer tu contraseña. Puedes
          activarla cuando quieras.
        </p>
      </template>
      <Button
        :label="session.usuario?.mfaHabilitado ? 'Configurar en otro teléfono' : 'Activar'"
        :loading="cargando"
        data-testid="activar-mfa"
        @click="enrolar"
      />
    </template>

    <form v-else-if="paso === 'escanear'" class="mfa__paso" @submit.prevent="verificar">
      <p>1. Escanea este código con tu app de autenticación.</p>
      <img
        :src="qr"
        alt="Código QR para la app de autenticación"
        width="220"
        height="220"
        data-testid="qr"
      />
      <p class="texto-secundario">
        ¿No puedes escanearlo? Escribe esta clave en la app:
        <code data-testid="clave">{{ clave }}</code>
      </p>
      <label for="mfa-codigo">2. Escribe el código de 6 dígitos que aparece en la app</label>
      <InputText
        id="mfa-codigo"
        v-model="codigo"
        inputmode="numeric"
        autocomplete="one-time-code"
        maxlength="7"
        data-testid="codigo"
      />
      <Button type="submit" label="Verificar" :loading="cargando" data-testid="verificar" />
    </form>

    <div v-else class="mfa__paso" data-testid="listo">
      <Message severity="success">Listo: la verificación en dos pasos está activa.</Message>
      <p>
        Guarda estos <strong>códigos de recuperación</strong> en un lugar seguro. Cada uno sirve una
        vez para entrar si pierdes tu teléfono. No se volverán a mostrar.
      </p>
      <ul class="mfa__codigos" data-testid="codigos">
        <li v-for="c in recuperacion" :key="c">
          <code>{{ c }}</code>
        </li>
      </ul>
      <Button label="Continuar" @click="router.push('/')" />
    </div>
  </section>
</template>

<style scoped>
.mfa {
  max-width: 34rem;
}

.mfa__paso {
  display: grid;
  gap: 0.75rem;
  justify-items: start;
}

.mfa__codigos {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.25rem 1.5rem;
  padding: 0;
  list-style: none;
}
</style>
