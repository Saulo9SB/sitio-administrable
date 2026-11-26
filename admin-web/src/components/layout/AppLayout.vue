<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import Button from 'primevue/button'
import Drawer from 'primevue/drawer'

import { urlArchivo } from '@/components/comunes/imagenes'
import { useIdentidadStore } from '@/stores/identidad'
import { useSessionStore } from '@/stores/session'

import SideNav from './SideNav.vue'

/**
 * Menú lateral fijo en escritorio; en pantallas < 992 px se abre como panel con el botón ☰.
 * ADM-041: la barra muestra el logo del negocio; sin logo, el nombre comercial en texto.
 */
const menuMovilAbierto = ref(false)
const session = useSessionStore()
const identidad = useIdentidadStore()
const router = useRouter()

async function salir() {
  await session.salir()
  await router.push({ name: 'login' })
}
</script>

<template>
  <div class="layout">
    <a class="saltar-al-contenido" href="#contenido">Saltar al contenido</a>

    <header class="layout__barra">
      <Button
        class="layout__hamburguesa"
        icon="pi pi-bars"
        text
        rounded
        aria-label="Abrir menú"
        data-testid="abrir-menu"
        @click="menuMovilAbierto = true"
      />
      <span class="layout__marca" data-testid="marca-negocio">
        <img
          v-if="identidad.logo"
          :src="urlArchivo(identidad.logo.clave)"
          :alt="identidad.logo.alt || identidad.nombre"
          class="layout__logo"
          data-testid="logo-encabezado"
        />
        <strong v-else>{{ identidad.nombre }}</strong>
      </span>
      <RouterLink
        v-if="session.usuario"
        :to="{ name: 'mfa' }"
        class="layout__usuario"
        data-testid="usuario-encabezado"
      >
        {{ session.usuario.nombre }} ·
        {{
          session.usuario.sucursalNombre ??
          (session.usuario.esAdministrador ? 'Todas las sucursales' : '')
        }}
      </RouterLink>
      <Button
        v-if="session.usuario"
        label="Salir"
        icon="pi pi-sign-out"
        text
        size="small"
        data-testid="salir"
        @click="salir"
      />
    </header>

    <aside class="layout__lateral" aria-label="Navegación">
      <SideNav />
    </aside>

    <Drawer v-model:visible="menuMovilAbierto" header="Menú" class="layout__drawer">
      <SideNav @navegar="menuMovilAbierto = false" />
    </Drawer>

    <main id="contenido" class="layout__contenido" tabindex="-1">
      <slot />
    </main>
  </div>
</template>

<style scoped>
.layout {
  display: grid;
  grid-template-columns: 16rem minmax(0, 1fr);
  grid-template-rows: auto 1fr;
  grid-template-areas:
    'barra barra'
    'lateral contenido';
  min-height: 100vh;
}

.layout__barra {
  grid-area: barra;
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem 1rem;
  border-bottom: 1px solid var(--p-content-border-color);
  background: var(--p-content-background);
  position: sticky;
  top: 0;
  z-index: 10;
}

.layout__usuario {
  margin-left: auto;
  font-size: 0.875rem;
}

.layout__marca {
  display: inline-flex;
  align-items: center;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.layout__logo {
  display: block;
  max-height: 2.25rem;
  max-width: 10rem;
  object-fit: contain;
}

.layout__hamburguesa {
  display: none;
}

.layout__lateral {
  grid-area: lateral;
  border-right: 1px solid var(--p-content-border-color);
  overflow-y: auto;
}

.layout__contenido {
  grid-area: contenido;
  min-width: 0; /* evita que tablas anchas generen scroll horizontal de toda la página */
  padding: 1.5rem;
}

.layout__contenido:focus {
  outline: none;
}

.saltar-al-contenido {
  position: absolute;
  left: -9999px;
}

.saltar-al-contenido:focus {
  left: 1rem;
  top: 0.5rem;
  z-index: 20;
  padding: 0.5rem 1rem;
  background: var(--p-content-background);
}

@media (max-width: 991px) {
  .layout {
    grid-template-columns: minmax(0, 1fr);
    grid-template-areas:
      'barra'
      'contenido';
  }

  .layout__lateral {
    display: none;
  }

  .layout__hamburguesa {
    display: inline-flex;
  }

  .layout__contenido {
    padding: 1rem;
  }
}
</style>
