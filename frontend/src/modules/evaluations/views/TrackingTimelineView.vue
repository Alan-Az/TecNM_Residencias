<script setup lang="ts">
import { UiBasePage } from '@/shared/components'
import { computed } from 'vue'
import { useAuthStore } from '@/modules/auth'
import AdvisorTrackingTimeline from '@/modules/evaluations/components/AdvisorTrackingTimeline.vue'

const authStore = useAuthStore()

const careerLabel = computed(() => {
  if (authStore.isCareerHead && authStore.user?.careerName) {
    return ` — ${authStore.user.careerName}`
  }
  return ''
})
</script>

<template>
  <UiBasePage
    :title="`Supervisión de Asesorías${careerLabel}`"
    description="Monitoreo continuo de seguimiento docente, ritmo de reuniones y detección temprana de inactividad"
  >
    <!-- Centro de Supervisión y Línea de Tiempo de Asesores -->
    <AdvisorTrackingTimeline />
  </UiBasePage>
</template>
