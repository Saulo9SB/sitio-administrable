<script setup lang="ts">
import { Menu, Search, ShoppingCart, X } from 'lucide-vue-next'

const identidad = useIdentidad()
const categorias = useMenuCategorias()
const cantidad = useCarritoCantidad()
const route = useRoute()

const abierto = ref(false)
const botonMenu = useTemplateRef<HTMLButtonElement>('botonMenu')
const panel = useTemplateRef<HTMLElement>('panel')

const etiquetaCarrito = computed(() =>
  cantidad.value === 1 ? 'Carrito, 1 producto' : `Carrito, ${cantidad.value} productos`,
)
const busqueda = computed(() => (typeof route.query.q === 'string' ? route.query.q : ''))

async function abrir() {
  abierto.value = true
  await nextTick()
  panel.value?.querySelector<HTMLElement>('a')?.focus()
}

function cerrar(devolverFoco = true) {
  if (!abierto.value) return
  abierto.value = false
  if (devolverFoco) botonMenu.value?.focus()
}

function alternar() {
  if (abierto.value) cerrar()
  else void abrir()
}

// Al navegar desde el menú móvil, se cierra sin robar el foco a la página nueva.
watch(() => route.fullPath, () => cerrar(false))
</script>

<template>
  <header class="encabezado" @keydown.esc="cerrar()">
    <div class="encabezado__fila contenedor">
      <button
        ref="botonMenu"
        type="button"
        class="encabezado__boton encabezado__menu"
        :aria-expanded="abierto"
        aria-controls="menu-movil"
        :aria-label="abierto ? 'Cerrar menú' : 'Abrir menú'"
        data-testid="abrir-menu"
        @click="alternar"
      >
        <X v-if="abierto" aria-hidden="true" :size="24" />
        <Menu v-else aria-hidden="true" :size="24" />
      </button>

      <NuxtLink to="/" class="encabezado__logo">
        <img v-if="identidad.logo" :src="identidad.logo.url" :alt="identidad.logo.alt" height="40" >
        <span v-else>{{ identidad.nombre }}</span>
      </NuxtLink>

      <nav class="encabezado__nav" aria-label="Principal">
        <ul>
          <li><NuxtLink to="/">Inicio</NuxtLink></li>
          <li><NuxtLink to="/productos">Productos</NuxtLink></li>
        </ul>
      </nav>

      <form class="encabezado__buscar" role="search" action="/productos" method="get">
        <label for="buscar-productos" class="solo-lectores">Buscar productos</label>
        <input
          id="buscar-productos"
          name="q"
          type="search"
          :value="busqueda"
          placeholder="Buscar productos"
          autocomplete="off"
          enterkeyhint="search"
        >
        <button type="submit" class="encabezado__boton" aria-label="Buscar">
          <Search aria-hidden="true" :size="20" />
        </button>
      </form>

      <NuxtLink to="/carrito" class="encabezado__boton encabezado__carrito" :aria-label="etiquetaCarrito">
        <ShoppingCart aria-hidden="true" :size="24" />
        <span v-if="cantidad > 0" class="encabezado__contador" aria-hidden="true" data-testid="contador-carrito">{{
          cantidad
        }}</span>
      </NuxtLink>
    </div>

    <nav v-if="categorias.length" class="categorias" aria-label="Categorías" data-testid="menu-categorias">
      <ul class="contenedor">
        <li v-for="c in categorias" :key="c.slug">
          <NuxtLink
            :to="{ path: '/productos', query: { categoria: c.slug } }"
            :aria-current="route.query.categoria === c.slug ? 'page' : undefined"
          >
            {{ c.nombre }}
          </NuxtLink>
        </li>
      </ul>
    </nav>

    <div v-show="abierto" id="menu-movil" ref="panel" class="menu-movil" data-testid="menu-movil">
      <nav aria-label="Menú">
        <ul>
          <li><NuxtLink to="/">Inicio</NuxtLink></li>
          <li><NuxtLink to="/productos">Productos</NuxtLink></li>
        </ul>
        <template v-if="categorias.length">
          <p class="menu-movil__titulo">Categorías</p>
          <ul>
            <li v-for="c in categorias" :key="c.slug">
              <NuxtLink :to="{ path: '/productos', query: { categoria: c.slug } }">{{ c.nombre }}</NuxtLink>
            </li>
          </ul>
        </template>
      </nav>
    </div>
  </header>
</template>

<style scoped>
.encabezado {
  position: sticky;
  top: 0;
  z-index: var(--z-sticky);
  background: var(--surface);
  border-bottom: 1px solid var(--border);
}

/* Móvil: ☰ · logo · carrito, y el buscador en la segunda fila a todo el ancho. */
.encabezado__fila {
  display: grid;
  grid-template-columns: auto 1fr auto;
  grid-template-areas:
    'menu logo carrito'
    'buscar buscar buscar';
  align-items: center;
  gap: var(--space-2);
  padding-block: var(--space-2);
}

.encabezado__menu {
  grid-area: menu;
}
.encabezado__logo {
  grid-area: logo;
  min-width: 0;
  min-height: var(--size-touch);
  display: flex;
  align-items: center;
  color: var(--text);
  text-decoration: none;
  font: var(--text-heading-3);
  font-weight: 700;
}
.encabezado__logo span {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.encabezado__logo img {
  height: 32px;
  width: auto;
}
.encabezado__nav {
  display: none;
}
.encabezado__buscar {
  grid-area: buscar;
  display: flex;
  min-width: 0;
}
.encabezado__carrito {
  grid-area: carrito;
}

.encabezado__boton {
  position: relative;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: var(--size-touch);
  min-height: var(--size-touch);
  padding: 0;
  border: 0;
  border-radius: var(--radius-md);
  background: transparent;
  color: var(--text);
  cursor: pointer;
}
.encabezado__boton:hover {
  background: var(--surface-sunken);
}

.encabezado__buscar input {
  flex: 1;
  min-width: 0;
  min-height: var(--size-control);
  padding: 0 var(--space-3);
  border: 1px solid var(--border-strong);
  border-right: 0;
  border-radius: var(--radius-md) 0 0 var(--radius-md);
  background: var(--surface);
  color: var(--text);
  font: var(--text-body);
}
.encabezado__buscar input::placeholder {
  color: var(--text-muted);
}
.encabezado__buscar button {
  border: 1px solid var(--border-strong);
  border-radius: 0 var(--radius-md) var(--radius-md) 0;
}

.encabezado__contador {
  position: absolute;
  top: 2px;
  right: 0;
  min-width: 20px;
  height: 20px;
  padding: 0 5px;
  border-radius: var(--radius-full);
  background: var(--accent);
  color: var(--on-accent);
  font: var(--text-badge);
  font-variant-numeric: tabular-nums;
  display: grid;
  place-items: center;
}

/* Barra de categorías: se desplaza dentro de sí misma, nunca la página. */
.categorias {
  display: none;
  border-top: 1px solid var(--border);
}
.categorias ul {
  display: flex;
  gap: var(--space-1);
  margin: 0 auto;
  padding-block: var(--space-1);
  list-style: none;
  overflow-x: auto;
  scrollbar-width: thin;
}
.categorias a,
.encabezado__nav a {
  display: inline-flex;
  align-items: center;
  min-height: var(--size-touch);
  padding: 0 var(--space-3);
  border-radius: var(--radius-md);
  color: var(--text);
  text-decoration: none;
  white-space: nowrap;
  font-weight: 500;
}
.categorias a:hover,
.encabezado__nav a:hover {
  background: var(--surface-sunken);
}
.categorias a[aria-current='page'],
.encabezado__nav a[aria-current='page'] {
  background: var(--primary-soft);
  color: var(--primary);
  font-weight: 600;
}

.menu-movil {
  border-top: 1px solid var(--border);
  background: var(--surface);
  padding: var(--space-2) var(--space-4) var(--space-4);
  box-shadow: var(--shadow-2);
}
.menu-movil ul {
  margin: 0;
  padding: 0;
  list-style: none;
}
.menu-movil a {
  display: flex;
  align-items: center;
  min-height: var(--size-touch);
  color: var(--text);
  text-decoration: none;
  font-weight: 500;
}
.menu-movil a[aria-current='page'] {
  color: var(--primary);
  font-weight: 700;
}
.menu-movil__titulo {
  margin: var(--space-3) 0 var(--space-1);
  font: var(--text-label);
  color: var(--text-muted);
}

/* Desde tableta: todo en una fila y sin menú ☰. */
@media (min-width: 768px) {
  .encabezado__fila {
    grid-template-columns: auto auto minmax(0, 1fr) auto;
    grid-template-areas: 'logo nav buscar carrito';
    gap: var(--space-4);
  }
  .encabezado__menu,
  .menu-movil {
    display: none !important;
  }
  .encabezado__nav {
    display: block;
    grid-area: nav;
  }
  .encabezado__nav ul {
    display: flex;
    gap: var(--space-1);
    margin: 0;
    padding: 0;
    list-style: none;
  }
  .encabezado__buscar {
    max-width: 480px;
    justify-self: end;
    width: 100%;
  }
  .encabezado__logo img {
    height: 40px;
  }
  .categorias {
    display: block;
  }
}
</style>
