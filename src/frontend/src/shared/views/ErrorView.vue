<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { ErrorStateCard } from '@/shared/components'

const route = useRoute()
const loginControlUrl = import.meta.env.VITE_LOGIN_CONTROL_URL || 'https://localhost:5175'

const errorType = computed(() => (route.meta.errorType === 'server' ? 'server' : 'forbidden'))

const presentation = computed(() => {
  if (errorType.value === 'server') {
    return {
      code: '500',
      badge: 'Servicio no disponible',
      tone: 'danger' as const,
      title: 'No fue posible procesar la solicitud',
      description: 'El servicio presentó un inconveniente temporal. Tu información permanece segura.',
      hint: 'Intenta recargar en unos momentos o regresa al inicio.',
    }
  }

  return {
    code: '403',
    badge: 'Acceso restringido',
    tone: 'danger' as const,
    title: 'No tienes permisos para ver esta sección',
    description: 'Esta pantalla está reservada para otro perfil dentro del Sistema de Residencias.',
    hint: 'Si necesitas acceso, solicítalo con Administración o tu Coordinación de Carrera.',
  }
})
</script>

<template>
  <ErrorStateCard
    :code="presentation.code"
    :badge="presentation.badge"
    :tone="presentation.tone"
    :title="presentation.title"
    :description="presentation.description"
    :hint="presentation.hint"
    primary-label="Volver al panel"
    primary-to="/dashboard"
    secondary-label="Ir al portal institucional"
    :secondary-href="loginControlUrl"
  />
</template>
