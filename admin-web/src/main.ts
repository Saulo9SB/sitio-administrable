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
import { cargarTemaInicial } from './tema/temaAdmin'
import { configurarHttp } from './api/http'
import { useIdentidadStore } from './stores/identidad'
import { useSessionStore } from './stores/session'

const app = createApp(App)

app.use(createPinia())
app.use(router)
app.use(PrimeVue, primeVueOptions)

// ADM-003: una sesión vencida (401) lleva al login sin recargar la página.
configurarHttp({
  alNoAutorizado: () => {
    useSessionStore().marcarAnonimo()
    const desde = router.currentRoute.value.fullPath
    void router.push({ name: 'login', query: desde === '/' ? {} : { desde } })
  },
  alMfaObligatorio: () => void router.push({ name: 'mfa' }),
})

app.mount('#app')

// ADM-040: el tema del negocio se aplica en cuanto llega; sin él, queda la paleta base.
// ADM-041: el mismo GET trae el logo que muestra el encabezado.
void cargarTemaInicial().then((tema) => {
  if (tema) useIdentidadStore().desdeTema(tema)
})
