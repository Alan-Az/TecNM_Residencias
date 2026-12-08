<script setup lang="ts">
import { ErrorStateCard } from '@/shared/components'
</script>

<template>
  <ErrorStateCard
    code="404"
    badge="Ruta no encontrada"
    tone="info"
    title="Página no encontrada"
    description="La dirección que solicitaste no existe o fue movida dentro del Sistema de Residencias."
    hint="Verifica la dirección o regresa al panel principal."
    primary-label="Volver al inicio"
    primary-to="/dashboard"
  />
</template>
