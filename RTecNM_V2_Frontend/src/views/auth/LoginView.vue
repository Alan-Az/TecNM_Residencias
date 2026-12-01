<script setup>
import { ref, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'

const router = useRouter()
const authStore = useAuthStore()
const loginControlUrl = import.meta.env.VITE_LOGIN_CONTROL_URL || 'https://localhost:5175'
const errorMessage = ref('')

onMounted(async () => {
  try {
    await authStore.completeCentralLogin()
    await router.replace('/dashboard')
  } catch (error) {
    errorMessage.value = error.response?.data?.message || 'No fue posible completar el acceso con LoginControl.'
  }
})
</script>

<template>
  <div class="login-main">
    <div class="login-card">
      <h1 class="login-title">Sistema de Residencias Profesionales TecNM</h1>
      <p v-if="errorMessage" class="tecnm-alert tecnm-alert-danger" role="alert">{{ errorMessage }}</p>
      <p v-else>Verificando acceso...</p>
      <a v-if="errorMessage" :href="loginControlUrl">Volver a LoginControl</a>
    </div>
  </div>
</template>
