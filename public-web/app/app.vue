<script setup lang="ts">
const { nombre } = useIdentidad()
useHead({ titleTemplate: (titulo) => (titulo ? `${titulo} · ${nombre}` : nombre) })
</script>

<template>
  <div>
    <NuxtRouteAnnouncer />
    <NuxtLayout>
      <NuxtPage />
    </NuxtLayout>
  </div>
</template>
