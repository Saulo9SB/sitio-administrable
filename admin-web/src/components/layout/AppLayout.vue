<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import Drawer from 'primevue/drawer'

import SideNav from './SideNav.vue'

/** Menú lateral fijo en escritorio; en pantallas < 992 px se abre como panel con el botón ☰. */
const menuMovilAbierto = ref(false)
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
      <strong class="layout__marca">Administración del sitio</strong>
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

.layout__marca {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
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
