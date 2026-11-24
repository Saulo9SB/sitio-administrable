import Aura from '@primeuix/themes/aura'
import type { PrimeVueConfiguration } from 'primevue/config'

/**
 * Configuración única de PrimeVue: la usan main.ts y las pruebas,
 * para que los componentes se monten igual en ambos.
 */
export const primeVueOptions: PrimeVueConfiguration = {
  theme: {
    preset: Aura,
    options: {
      darkModeSelector: '.app-dark',
    },
  },
}
