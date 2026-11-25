<template>
  <div>
    <a href="#contenido" class="saltar">Saltar al contenido</a>
    <AppEncabezado />
    <main id="contenido" tabindex="-1">
      <slot />
    </main>
  </div>
</template>
