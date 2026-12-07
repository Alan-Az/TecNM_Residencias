<script setup lang="ts">
import { UiDialog } from '@/shared/components'

withDefaults(defineProps<{ title?: string; maxWidth?: string; closable?: boolean }>(), {
  title: '',
  maxWidth: '640px',
  closable: true,
})
const model = defineModel<boolean>({ default: false })
const emit = defineEmits<{ close: [] }>()
</script>

<template>
  <UiDialog
    v-model="model"
    class="tecnm-dialog"
    :title="title"
    :dismissible="closable"
    dismiss-on-backdrop
    :style="{ maxWidth }"
    @dismiss="emit('close')"
  >
    <template #title>
      <span class="tecnm-modal-title"><slot name="title">{{ title }}</slot></span>
    </template>
    <template v-if="closable" #close="{ dismiss }">
      <button type="button" class="tecnm-modal-close" aria-label="Cerrar" @click="dismiss">&times;</button>
    </template>
    <div class="tecnm-card-body tecnm-dialog-body"><slot /></div>
    <template v-if="$slots.footer" #actions>
      <div class="tecnm-modal-footer"><slot name="footer" /></div>
    </template>
  </UiDialog>
</template>

<style scoped>
.tecnm-dialog {
  width: calc(100% - 2rem);
  max-height: calc(100dvh - 2rem);
}
.tecnm-dialog-body { padding: 1.25rem 0; }
.tecnm-modal-footer { width: 100%; }
</style>
