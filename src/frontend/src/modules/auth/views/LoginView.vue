<script setup lang="ts">
import { UiAlert, UiBasePage } from '@/shared/components'
import { ref, onMounted } from 'vue'
import { isAxiosError } from 'axios'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/modules/auth'

const router = useRouter()
const authStore = useAuthStore()
const loginControlUrl = import.meta.env.VITE_LOGIN_CONTROL_URL || 'https://localhost:5175'
const errorMessage = ref('')

onMounted(async () => {
  try {
    await authStore.completeCentralLogin()
    await router.replace('/dashboard')
  } catch (error) {
    const message: unknown = isAxiosError(error) ? error.response?.data?.message : undefined
    errorMessage.value = (typeof message === 'string' ? message : '') || 'No fue posible completar el acceso con LoginControl.'
  }
})
</script>

<template>
  <UiBasePage :fluid="false" class="login-main">
    <div class="login-card">
      <h1 class="login-title">Sistema de Residencias Profesionales TecNM</h1>
      <UiAlert v-if="errorMessage" tone="danger" role="alert">{{ errorMessage }}</UiAlert>
      <p v-else>Verificando acceso...</p>
      <a v-if="errorMessage" :href="loginControlUrl">Volver a LoginControl</a>
    </div>
  </UiBasePage>
</template>
