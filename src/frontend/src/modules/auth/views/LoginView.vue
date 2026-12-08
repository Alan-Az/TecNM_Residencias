<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/modules/auth'
import { ErrorStateCard } from '@/shared/components'
import { parseAccessError, type AccessErrorPresentation } from '@/shared/api'

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const errorState = ref<AccessErrorPresentation | null>(null)
const loginControlUrl = import.meta.env.VITE_LOGIN_CONTROL_URL || 'https://localhost:5175'

onMounted(async () => {
  const reason = typeof route.query.reason === 'string' ? route.query.reason : undefined
  if (reason === 'session-expired' && !authStore.hasValidSession()) {
    try {
      await authStore.completeCentralLogin()
      await router.replace('/dashboard')
      return
    } catch (error) {
      errorState.value = parseAccessError(error, reason)
      return
    }
  }

  try {
    await authStore.completeCentralLogin()
    await router.replace('/dashboard')
  } catch (error) {
    errorState.value = parseAccessError(error, reason)
  }
})
</script>

<template>
  <ErrorStateCard
    v-if="errorState"
    :code="errorState.code"
    :badge="errorState.badge"
    :tone="errorState.tone"
    :title="errorState.title"
    :description="errorState.description"
    :items="errorState.items"
    :hint="errorState.hint"
    secondary-label="Ir al portal institucional"
    :secondary-href="loginControlUrl"
  />

  <main v-else class="tecnm-error-shell" aria-busy="true">
    <section class="tecnm-error-card">
      <h1 class="tecnm-error-title">Sistema de Residencias Profesionales TecNM</h1>
      <p class="tecnm-error-loading">Verificando acceso institucional...</p>
    </section>
  </main>
</template>
