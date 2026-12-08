<script setup lang="ts">
import type { ProjectDocItem } from '../composables/useProjectReview'

defineProps<{
  isOpen: boolean
  doc: ProjectDocItem | null
  objectUrl: string | null
}>()

const emit = defineEmits<{
  close: []
  download: [doc: ProjectDocItem, defaultFileName: string]
}>()

function isImage(fileName?: string) {
  const lower = (fileName || '').toLowerCase()
  return lower.endsWith('.png') || lower.endsWith('.jpg') || lower.endsWith('.jpeg')
}
</script>

<template>
  <div
    v-if="isOpen"
    id="previewDocModal"
    class="tecnm-modal-backdrop"
    role="dialog"
    aria-modal="true"
    style="z-index: 1060;"
    @click.self="emit('close')"
  >
    <div class="tecnm-modal" style="max-width: 950px; width: 92vw; max-height: 90vh; display: flex; flex-direction: column;">
      <div class="tecnm-modal-header" style="display: flex; justify-content: space-between; align-items: center;">
        <h3 class="tecnm-modal-title">
          Vista Previa: <span id="previewDocName">{{ doc?.fileName }}</span>
        </h3>
        <div style="display: flex; gap: 0.5rem; align-items: center;">
          <button
            v-if="doc"
            type="button"
            class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
            @click="emit('download', doc, doc.fileName || 'documento.pdf')"
          >
            Descargar
          </button>
          <button
            type="button"
            class="tecnm-modal-close"
            aria-label="Cerrar vista previa"
            @click="emit('close')"
          >
            &times;
          </button>
        </div>
      </div>
      <div
        class="tecnm-modal-body"
        style="flex: 1; min-height: 520px; height: 75vh; padding: 0; background-color: var(--tecnm-gray-100); display: flex; align-items: center; justify-content: center; overflow: hidden;"
      >
        <div v-if="!objectUrl" class="tecnm-spinner"></div>
        <img
          v-else-if="isImage(doc?.fileName)"
          :src="objectUrl"
          alt="Vista previa del documento"
          style="max-width: 100%; max-height: 100%; object-fit: contain;"
        />
        <embed
          v-else
          :src="objectUrl"
          type="application/pdf"
          style="width: 100%; height: 100%; border: none;"
        />
      </div>
      <div class="tecnm-modal-footer">
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="emit('close')"
        >
          Cerrar Vista Previa
        </button>
      </div>
    </div>
  </div>
</template>
