import { createApp } from 'vue'
import { createPinia } from 'pinia'
import router from '@/app/router'
import App from './App.vue'

// Estilos globales institucionales TecNM (Template + puente de tokens)
import '@/shared/styles/global.css'
import '@/assets/css/tecnm-theme.css'
import '@/assets/css/main.css'

const app = createApp(App)
const pinia = createPinia()

app.use(pinia)
app.use(router)

app.mount('#app')
