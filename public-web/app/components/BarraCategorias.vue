<script setup lang="ts">
import { computed } from 'vue'
import { dividirMenu, type CategoriaMenu } from '../utils/menu'

/**
 * PUB-038: barra de categorías de escritorio. Se desplaza dentro de sí misma (nunca la página) y
 * agrupa en "Más" las que no caben. La categoría activa se marca con aria-current.
 */
const props = defineProps<{ categorias: CategoriaMenu[]; activa?: string | null }>()
const partes = computed(() => dividirMenu(props.categorias))
const enlace = (slug: string) => ({ path: '/productos', query: { categoria: slug } })
const masActiva = computed(() => partes.value.mas.some((c) => c.slug === props.activa))
</script>

<template>
  <nav class="categorias" aria-label="Categorías" data-testid="menu-categorias">
    <div class="contenedor categorias__fila">
      <ul class="categorias__lista">
        <li v-for="c in partes.visibles" :key="c.slug">
          <NuxtLink :to="enlace(c.slug)" :aria-current="activa === c.slug ? 'page' : undefined">
            {{ c.nombre }}
          </NuxtLink>
        </li>
      </ul>
      <details v-if="partes.mas.length" class="categorias__mas">
        <summary :class="{ activa: masActiva }" data-testid="categorias-mas">Más</summary>
        <ul>
          <li v-for="c in partes.mas" :key="c.slug">
            <NuxtLink :to="enlace(c.slug)" :aria-current="activa === c.slug ? 'page' : undefined">
              {{ c.nombre }}
            </NuxtLink>
          </li>
        </ul>
      </details>
    </div>
  </nav>
</template>

<style scoped>
.categorias {
  border-top: 1px solid var(--border);
}
.categorias__fila {
  display: flex;
  align-items: center;
  gap: var(--space-1);
  margin: 0 auto;
  padding-block: var(--space-1);
}
.categorias__lista {
  display: flex;
  flex: 1;
  min-width: 0;
  gap: var(--space-1);
  margin: 0;
  padding: 0;
  list-style: none;
  overflow-x: auto;
  scrollbar-width: thin;
}
.categorias a,
.categorias summary {
  display: inline-flex;
  align-items: center;
  min-height: var(--size-touch);
  padding: 0 var(--space-3);
  border-radius: var(--radius-md);
  color: var(--text);
  text-decoration: none;
  white-space: nowrap;
  font-weight: 500;
  cursor: pointer;
}
.categorias a:hover,
.categorias summary:hover {
  background: var(--surface-sunken);
}
.categorias a[aria-current='page'],
.categorias summary.activa {
  background: var(--primary-soft);
  color: var(--primary);
  font-weight: 600;
}
.categorias__mas {
  position: relative;
}
.categorias__mas ul {
  position: absolute;
  right: 0;
  z-index: var(--z-dropdown, 20);
  min-width: 12rem;
  margin: 0;
  padding: var(--space-1);
  list-style: none;
  background: var(--surface);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-2);
}
.categorias__mas ul a {
  display: flex;
}
</style>
