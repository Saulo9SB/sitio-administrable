import { definePreset } from '@primeuix/themes'
import Aura from '@primeuix/themes/aura'
import type { PrimeVueConfiguration } from 'primevue/config'

/**
 * Ajustes del sistema de diseño "Tienda local" sobre Aura. El rojo de Aura (#ef4444) da 3.76:1
 * con texto blanco y no pasa AA: los botones de peligro usan `danger` del sistema (#b3261e,
 * 6.6:1). Los colores de marca los aplicará ADM-040 con @sitio/tema.
 */
const DANGER = {
  fondo: 'light-dark(#b3261e, #f08b83)',
  fondoHover: 'light-dark(#93201a, #f5a8a2)',
  fondoActivo: 'light-dark(#7a1b16, #f8c4bf)',
  texto: 'light-dark(#ffffff, #2a0c0a)',
  suave: 'light-dark(#fbe4e2, #3b1a18)',
}

export const TiendaPreset = definePreset(Aura, {
  components: {
    button: {
      root: {
        danger: {
          background: DANGER.fondo,
          hoverBackground: DANGER.fondoHover,
          activeBackground: DANGER.fondoActivo,
          borderColor: DANGER.fondo,
          hoverBorderColor: DANGER.fondoHover,
          activeBorderColor: DANGER.fondoActivo,
          color: DANGER.texto,
          hoverColor: DANGER.texto,
          activeColor: DANGER.texto,
          focusRing: { color: DANGER.fondo, shadow: 'none' },
        },
      },
      outlined: {
        danger: {
          color: DANGER.fondo,
          borderColor: DANGER.fondo,
          hoverBackground: DANGER.suave,
          activeBackground: DANGER.suave,
        },
      },
      text: {
        danger: {
          color: DANGER.fondo,
          hoverBackground: DANGER.suave,
          activeBackground: DANGER.suave,
        },
      },
    },
  },
})

/**
 * Configuración única de PrimeVue: la usan main.ts y las pruebas,
 * para que los componentes se monten igual en ambos.
 */
export const primeVueOptions: PrimeVueConfiguration = {
  theme: {
    preset: TiendaPreset,
    options: {
      darkModeSelector: '.app-dark',
    },
  },
}
