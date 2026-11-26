<script setup lang="ts">
import { computed } from 'vue'
import type { TokensTema } from '@sitio/tema'

/**
 * Muestra cómo se ven los colores en la tienda (ADM-039): botón primario, badges de estado,
 * tarjeta de producto con "Agregar" y contador del carrito. Los tokens se aplican solo a este
 * bloque (variables CSS en línea), así la vista previa no cambia el resto del admin.
 * ADM-041: la barra lleva el logo del negocio; sin logo, el nombre comercial en texto.
 */
const props = withDefaults(
  defineProps<{
    tokens: TokensTema
    modo: 'claro' | 'oscuro'
    logo?: { url: string; alt: string } | null
    nombre?: string
  }>(),
  { logo: null, nombre: 'Mi tienda' },
)

const estilo = computed(() => ({
  ...Object.fromEntries(Object.entries(props.tokens).map(([k, v]) => [`--${k}`, v])),
  '--fondo': props.modo === 'claro' ? '#ffffff' : '#18181b',
  '--texto': props.modo === 'claro' ? '#1c1b19' : '#f4f4f5',
  '--borde': props.modo === 'claro' ? '#e4e4e7' : '#3f3f46',
}))
</script>

<template>
  <figure
    class="previa"
    :style="estilo"
    :data-modo="modo"
    :aria-label="`Vista previa en modo ${modo}`"
  >
    <figcaption class="previa__titulo">{{ modo === 'claro' ? 'Claro' : 'Oscuro' }}</figcaption>
    <div class="previa__barra">
      <img
        v-if="logo"
        :src="logo.url"
        :alt="logo.alt || nombre"
        class="previa__logo"
        data-testid="previa-logo"
      />
      <strong v-else data-testid="previa-nombre">{{ nombre }}</strong>
      <span class="previa__carrito" aria-label="Carrito con 3 productos">
        <i class="pi pi-shopping-cart" aria-hidden="true" />
        <span class="previa__contador" data-testid="contador">3</span>
      </span>
    </div>
    <div class="previa__tarjeta">
      <div class="previa__imagen" aria-hidden="true" />
      <span class="previa__nuevo">Nuevo</span>
      <p class="previa__nombre">Ramo de rosas rojas</p>
      <p class="previa__precio">$450.00</p>
      <button type="button" class="previa__agregar" tabindex="-1">Agregar</button>
    </div>
    <div class="previa__acciones">
      <button type="button" class="previa__primario" tabindex="-1">Confirmar pedido</button>
      <span class="previa__badge">Disponible</span>
    </div>
  </figure>
</template>

<style scoped>
.previa {
  margin: 0;
  padding: 1rem;
  border-radius: 0.75rem;
  border: 1px solid var(--borde);
  background: var(--fondo);
  color: var(--texto);
  display: grid;
  gap: 0.75rem;
}

.previa__titulo {
  font-size: 0.85rem;
  font-weight: 600;
}

.previa__barra {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0.5rem 0.75rem;
  border-radius: 0.5rem;
  background: var(--primary);
  color: var(--on-primary);
}

.previa__carrito {
  position: relative;
}

.previa__logo {
  display: block;
  max-height: 1.75rem;
  max-width: 8rem;
  object-fit: contain;
}

.previa__contador {
  position: absolute;
  top: -0.6rem;
  right: -0.8rem;
  min-width: 1.25rem;
  padding: 0 0.3rem;
  border-radius: 999px;
  background: var(--accent);
  color: var(--on-accent);
  font-size: 0.75rem;
  text-align: center;
}

.previa__tarjeta {
  position: relative;
  border: 1px solid var(--borde);
  border-radius: 0.5rem;
  padding: 0.75rem;
  display: grid;
  gap: 0.25rem;
}

.previa__imagen {
  height: 4rem;
  border-radius: 0.375rem;
  background: var(--primary-soft);
}

.previa__nuevo {
  position: absolute;
  top: 1rem;
  left: 1rem;
  padding: 0 0.4rem;
  border-radius: 0.25rem;
  background: var(--accent-soft);
  color: var(--accent-text);
  font-size: 0.75rem;
  font-weight: 600;
}

.previa__nombre,
.previa__precio {
  margin: 0;
}

.previa__precio {
  font-weight: 700;
}

.previa__agregar,
.previa__primario {
  border: 0;
  border-radius: 0.375rem;
  padding: 0.45rem 0.75rem;
  font: inherit;
  cursor: default;
}

.previa__agregar {
  background: var(--accent);
  color: var(--on-accent);
}

.previa__primario {
  background: var(--primary);
  color: var(--on-primary);
}

.previa__acciones {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex-wrap: wrap;
}

.previa__badge {
  padding: 0.1rem 0.5rem;
  border-radius: 999px;
  background: var(--primary-soft);
  color: var(--primary);
  font-size: 0.8rem;
  font-weight: 600;
}
</style>
