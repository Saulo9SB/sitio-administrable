import 'primeicons/primeicons.css'
// Tokens del sistema de diseño: colores de señal (fijos) y de marca base (generados por @sitio/tema).
import './assets/tokens-estado.css'
import './assets/tema-base.css'
import './assets/main.css'

import { createApp } from 'vue'
import { createPinia } from 'pinia'
import PrimeVue from 'primevue/config'

import App from './App.vue'
import router from './router'
import { primeVueOptions } from './plugins/primevue'

const app = createApp(App)

app.use(createPinia())
app.use(router)
app.use(PrimeVue, primeVueOptions)

app.mount('#app')
