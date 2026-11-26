/** PUB-022: recupera el carrito guardado al abrir el sitio y lo ata a la sucursal elegida. */
export default defineNuxtPlugin(() => {
  const carrito = useCarrito()
  carrito.cargar()
  const { actual } = useSucursal()
  watch(
    () => actual.value?.id ?? null,
    (id) => {
      if (id) carrito.usarSucursal(id)
    },
    { immediate: true },
  )
})
