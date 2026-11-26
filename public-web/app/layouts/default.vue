<script setup lang="ts">
/** Layout público: encabezado, sucursal y estado de la tienda (PUB-017), contenido y footer (PUB-009). */
const { data: pagina } = usePagina()
const { nombre } = useIdentidad()
const { imagesOrigin } = useRuntimeConfig().public
const { data: tienda } = useTienda()
const sucursal = useSucursal()
onMounted(sucursal.cargar)

async function cambiarSucursal() {
  sucursal.cambiar()
  await navigateTo('/productos')
}
</script>

<template>
  <div>
    <a href="#contenido" class="saltar">Saltar al contenido</a>
    <AppEncabezado />
    <AvisoTienda
      :sucursal="sucursal.actual.value?.nombre ?? null"
      :puede-cambiar="sucursal.sucursales.value.length > 1"
      :abierta="tienda?.abierta ?? true"
      :mensaje-cerrada="tienda?.mensajeCerrada ?? null"
      @cambiar="cambiarSucursal"
    />
    <main id="contenido" tabindex="-1">
      <slot />
    </main>
    <PieDePagina :footer="pagina?.footer ?? null" :nombre="nombre" :origen="imagesOrigin" />
  </div>
</template>
