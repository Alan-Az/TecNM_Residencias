<script setup lang="ts">
defineProps<{
  isOpen: boolean
  previewDoc: any
  previewObjectUrl: string | null
}>()

const emit = defineEmits<{
  close: []
  download: [doc: any]
}>()
</script>

<template>
  <div
    id="previewModal"
    class="modal-backdrop"
    :class="{ active: isOpen }"
    aria-modal="true"
    role="dialog"
  >
    <div class="modal-card modal-card-wide" style="max-width: 900px; width: 90vw;">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">
          Vista Previa: <span id="previewDocName">{{ previewDoc?.fileName }}</span>
        </h3>
        <button
          id="closePreviewModalBtn"
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>
      <div
        id="previewContainer"
        class="document-preview-container"
        style="min-height: 500px; height: 75vh; width: 100%; display: flex; align-items: center; justify-content: center; background-color: var(--tecnm-gray-100); border-radius: var(--tecnm-radius-sm); overflow: hidden;"
      >
        <div v-if="!previewObjectUrl" class="tecnm-spinner"></div>
        <img
          v-else-if="previewDoc?.fileName?.toLowerCase().endsWith('.png') || previewDoc?.fileName?.toLowerCase().endsWith('.jpg') || previewDoc?.fileName?.toLowerCase().endsWith('.jpeg')"
          :src="previewObjectUrl"
          alt="Vista previa del documento"
          style="max-width: 100%; max-height: 100%; object-fit: contain;"
        />
        <div
          v-else-if="previewDoc?.fileName?.toLowerCase().endsWith('.doc') || previewDoc?.fileName?.toLowerCase().endsWith('.docx')"
          style="padding: 3rem 2rem; text-align: center; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 1rem;"
        >
          <span style="font-size: 4rem;">📄</span>
          <h4 style="margin: 0; color: var(--color-text-primary);">{{ previewDoc?.fileName }}</h4>
          <p style="margin: 0; color: var(--color-text-muted); max-width: 480px; font-size: 0.95rem;">
            Los documentos de Word (.docx / .doc) se descargan directamente para su lectura y edición en Microsoft Word o LibreOffice.
          </p>
          <button
            type="button"
            class="tecnm-btn tecnm-btn-primary"
            @click="emit('download', previewDoc)"
          >
            📥 Descargar Documento Word
          </button>
        </div>
        <embed
          v-else
          :src="previewObjectUrl"
          type="application/pdf"
          style="width: 100%; height: 100%; border: none;"
        />
      </div>
    </div>
  </div>
</template>
