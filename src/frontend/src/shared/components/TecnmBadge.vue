<script setup>
import { computed } from 'vue'
import { UiBadge } from '@/shared/components'

const props = defineProps({
  type: {
    type: String,
    default: '', // approved | pending | rejected | neutral | info | warning
  },
  status: {
    type: [String, Boolean, Number],
    default: '',
  },
  label: {
    type: String,
    default: '',
  },
})

const parsed = computed(() => {
  if (props.status === true || props.status === 1) {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-approved',
      tone: mapTypeToTone(props.type || 'approved'),
      text: props.label || 'Activo',
    }
  }
  if (props.status === false || props.status === 0) {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-rejected',
      tone: mapTypeToTone(props.type || 'rejected'),
      text: props.label || 'Inactivo',
    }
  }

  const s = String(props.status || '').trim().toLowerCase()

  if (s === 'draft' || s === 'borrador') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-neutral',
      tone: mapTypeToTone(props.type || 'neutral'),
      text: props.label || 'Borrador',
    }
  }
  if (s === 'approved' || s === 'aprobado' || s === 'autorizado' || s === 'vigente') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-approved',
      tone: mapTypeToTone(props.type || 'approved'),
      text: props.label || 'Aprobado',
    }
  }
  if (s === 'in_progress' || s === 'inprogress' || s === 'en_progreso' || s === 'en progreso') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-approved',
      tone: mapTypeToTone(props.type || 'approved'),
      text: props.label || 'En Progreso',
    }
  }
  if (s === 'completed' || s === 'completado' || s === 'finalizado') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-approved',
      tone: mapTypeToTone(props.type || 'approved'),
      text: props.label || 'Completado',
    }
  }
  if (s === 'rejected' || s === 'rechazado' || s === 'correcciones' || s === 'correcciones requeridas') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-rejected',
      tone: mapTypeToTone(props.type || 'rejected'),
      text: props.label || 'Correcciones Requeridas',
    }
  }
  if (s === 'cancelled' || s === 'cancelado' || s === 'baja' || s === 'eliminado') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-rejected',
      tone: mapTypeToTone(props.type || 'rejected'),
      text: props.label || 'Cancelado',
    }
  }
  if (s === 'active' || s === 'activo') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-approved',
      tone: mapTypeToTone(props.type || 'approved'),
      text: props.label || 'Activo',
    }
  }
  if (s === 'inactive' || s === 'inactivo') {
    return {
      cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-rejected',
      tone: mapTypeToTone(props.type || 'rejected'),
      text: props.label || 'Inactivo',
    }
  }

  return {
    cssClass: props.type ? `tecnm-badge-${props.type}` : 'tecnm-badge-pending',
    tone: mapTypeToTone(props.type || 'pending'),
    text: props.label || 'En Revisión',
  }
})

function mapTypeToTone(type) {
  if (type === 'approved' || type === 'success') return 'success'
  if (type === 'rejected' || type === 'danger') return 'danger'
  if (type === 'pending' || type === 'warning') return 'warning'
  if (type === 'purple') return 'purple'
  return 'info'
}
</script>

<template>
  <UiBadge :tone="parsed.tone" class="tecnm-badge" :class="parsed.cssClass">
    <slot>{{ parsed.text }}</slot>
  </UiBadge>
</template>
