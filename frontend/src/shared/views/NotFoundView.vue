<script setup lang="ts">
import { UiBasePage, UiCard } from '@/shared/components'
</script>

<template>
  <UiBasePage :fluid="false" title="Página no encontrada">
    <UiCard>
      <p>La dirección que solicitaste no existe.</p>
      <RouterLink to="/">Volver al inicio</RouterLink>
    </UiCard>
  </UiBasePage>
</template>
