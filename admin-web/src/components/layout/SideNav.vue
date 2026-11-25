<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'

import { menuVisible } from '@/navigation/menu'
import { useSessionStore } from '@/stores/session'

const emit = defineEmits<{ navegar: [] }>()

const session = useSessionStore()
const secciones = computed(() => menuVisible(session.puede))
</script>

<template>
  <nav class="side-nav" aria-label="Menú principal">
    <div v-for="seccion in secciones" :key="seccion.titulo" class="side-nav__seccion">
      <h2 class="side-nav__titulo">{{ seccion.titulo }}</h2>
      <ul>
        <li v-for="item in seccion.items" :key="item.ruta">
          <RouterLink
            :to="{ name: item.ruta }"
            class="side-nav__link"
            :data-testid="`nav-${item.ruta}`"
            @click="emit('navegar')"
          >
            <i :class="item.icono" aria-hidden="true"></i>
            <span>{{ item.etiqueta }}</span>
          </RouterLink>
        </li>
      </ul>
    </div>
  </nav>
</template>

<style scoped>
.side-nav {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
  padding: 1rem 0.75rem;
}

.side-nav__titulo {
  margin: 0 0 0.25rem;
  padding: 0 0.75rem;
  font-size: 0.75rem;
  font-weight: 600;
  letter-spacing: 0.04em;
  text-transform: uppercase;
  color: var(--p-text-muted-color);
}

ul {
  list-style: none;
  margin: 0;
  padding: 0;
}

.side-nav__link {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  min-height: 2.75rem; /* objetivo táctil cómodo en móvil */
  padding: 0.5rem 0.75rem;
  border-radius: var(--p-border-radius-md);
  color: var(--p-text-color);
  text-decoration: none;
}

.side-nav__link:hover {
  background: var(--p-content-hover-background);
}

.side-nav__link:focus-visible {
  outline: 2px solid var(--p-primary-color);
  outline-offset: 2px;
}

.side-nav__link.router-link-exact-active {
  background: var(--p-highlight-background);
  color: var(--p-highlight-color);
  font-weight: 600;
}
</style>
