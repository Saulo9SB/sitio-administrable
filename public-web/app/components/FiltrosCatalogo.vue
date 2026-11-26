<script setup lang="ts">
import { reactive, watch } from 'vue'
import { ORDENES, type FiltrosCatalogo } from '../utils/catalogo'

/**
 * PUB-018: buscador, categoría, marca y orden. Emite los filtros completos al cambiar cualquiera;
 * la página los pone en la URL.
 */
const props = defineProps<{
  filtros: FiltrosCatalogo
  categorias: { slug: string; nombre: string }[]
  marcas: { slug: string; nombre: string }[]
}>()
const emit = defineEmits<{ cambiar: [filtros: FiltrosCatalogo] }>()

const local = reactive<FiltrosCatalogo>({ ...props.filtros })
watch(
  () => props.filtros,
  (f) => Object.assign(local, f),
)

const enviar = () => emit('cambiar', { ...local })
</script>

<template>
  <form class="filtros" role="search" data-testid="filtros" @submit.prevent="enviar">
    <div class="filtros__campo filtros__buscar">
      <label for="filtro-q">Buscar</label>
      <input id="filtro-q" v-model="local.q" type="search" maxlength="100" enterkeyhint="search" >
    </div>
    <div v-if="categorias.length" class="filtros__campo">
      <label for="filtro-categoria">Categoría</label>
      <select id="filtro-categoria" v-model="local.categoria" data-testid="filtro-categoria" @change="enviar">
        <option value="">Todas</option>
        <option v-for="c in categorias" :key="c.slug" :value="c.slug">{{ c.nombre }}</option>
      </select>
    </div>
    <div v-if="marcas.length" class="filtros__campo">
      <label for="filtro-marca">Marca</label>
      <select id="filtro-marca" v-model="local.marca" data-testid="filtro-marca" @change="enviar">
        <option value="">Todas</option>
        <option v-for="m in marcas" :key="m.slug" :value="m.slug">{{ m.nombre }}</option>
      </select>
    </div>
    <div class="filtros__campo">
      <label for="filtro-orden">Ordenar por</label>
      <select id="filtro-orden" v-model="local.orden" data-testid="filtro-orden" @change="enviar">
        <option value="">Predeterminado</option>
        <option v-for="o in ORDENES" :key="o.valor" :value="o.valor">{{ o.etiqueta }}</option>
      </select>
    </div>
    <button type="submit" class="filtros__boton">Buscar</button>
  </form>
</template>

<style scoped>
.filtros {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
  gap: var(--space-3);
  align-items: end;
  margin-block: var(--space-4);
}
.filtros__buscar {
  grid-column: 1 / -1;
}
.filtros__campo {
  display: grid;
  gap: var(--space-1);
}
.filtros label {
  font: var(--text-label, inherit);
  color: var(--text-muted);
}
.filtros input,
.filtros select {
  min-height: var(--size-control);
  padding: 0 var(--space-3);
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-md);
  background: var(--surface);
  color: var(--text);
  font: var(--text-body);
}
.filtros__boton {
  min-height: var(--size-control);
  border: 0;
  border-radius: var(--radius-md);
  background: var(--primary);
  color: var(--on-primary, #fff);
  font-weight: 600;
  cursor: pointer;
}
@media (min-width: 768px) {
  .filtros__buscar {
    grid-column: auto / span 2;
  }
}
</style>
