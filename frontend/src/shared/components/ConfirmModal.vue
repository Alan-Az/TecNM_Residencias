<script setup lang="ts">
import TecnmModal from './TecnmModal.vue'
import { useConfirm } from '@/shared/composables/useConfirm'

const {
  isVisible,
  confirmTitle,
  confirmMessage,
  confirmOkText,
  confirmCancelText,
  handleOk,
  handleCancel,
} = useConfirm()
</script>

<template>
  <TecnmModal v-model="isVisible" :title="confirmTitle" max-width="480px" @close="handleCancel">
    <p>{{ confirmMessage }}</p>
    <template #footer>
      <button type="button" class="tecnm-btn tecnm-btn-secondary" @click="handleCancel">
        {{ confirmCancelText }}
      </button>
      <button type="button" class="tecnm-btn tecnm-btn-primary" @click="handleOk">
        {{ confirmOkText }}
      </button>
    </template>
  </TecnmModal>
</template>
