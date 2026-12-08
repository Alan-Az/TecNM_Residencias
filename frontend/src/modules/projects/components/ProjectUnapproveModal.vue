<script setup lang="ts">
import type { ProjectItem } from '../composables/useProjectReview'

defineProps<{
  isOpen: boolean
  project: ProjectItem | null
  targetStatus: string
  comments: string
  isDisapproving: boolean
  mutationPending: boolean
}>()

const emit = defineEmits<{
  close: []
  'update:targetStatus': [value: string]
  'update:comments': [value: string]
  confirm: []
}>()
</script>

<template>
  <div
    v-if="isOpen && project"
    id="disapproveModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    style="z-index: 1070;"
    @click.self="emit('close')"
  >
    <div class="modal-card" style="max-width: 600px; width: 95vw;">
      <div class="modal-header">
        <h3 class="modal-title">Desaprobar Anteproyecto</h3>
        <button
          type="button"
          class="modal-close"
          aria-label="Cerrar modal"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>
      <div class="modal-body">
        <p style="margin-bottom: 1rem; color: var(--tecnm-gray-700);">
          Seleccione el estado de retorno para el anteproyecto <strong>{{ project.title }}</strong> y registre las observaciones obligatorias para el residente:
        </p>

        <div class="tecnm-form-group">
          <label class="tecnm-field-label">Acción de Desaprobación *</label>
          <div style="display: flex; flex-direction: column; gap: 0.5rem; margin-top: 0.5rem;">
            <label style="display: flex; align-items: center; gap: 0.5rem; cursor: pointer;">
              <input
                :checked="targetStatus === 'rejected'"
                type="radio"
                value="rejected"
                @change="emit('update:targetStatus', 'rejected')"
              />
              <span><strong>Solicitar Correcciones</strong> (Devolver con observaciones al alumno)</span>
            </label>
            <label style="display: flex; align-items: center; gap: 0.5rem; cursor: pointer;">
              <input
                :checked="targetStatus === 'under_review'"
                type="radio"
                value="under_review"
                @change="emit('update:targetStatus', 'under_review')"
              />
              <span><strong>Regresar a Revisión</strong> (Poner en dictamen pendiente)</span>
            </label>
          </div>
        </div>

        <div class="tecnm-form-group" style="margin-top: 1rem;">
          <label for="disapproveComments" class="tecnm-field-label">
            Observaciones del Dictamen / Motivo *
          </label>
          <textarea
            id="disapproveComments"
            :value="comments"
            class="tecnm-form-control"
            rows="4"
            placeholder="Explique detalladamente las razones técnicas u operativas por las cuales se desaprueba el anteproyecto..."
            :disabled="isDisapproving"
            @input="emit('update:comments', ($event.target as HTMLTextAreaElement).value)"
          ></textarea>
        </div>
      </div>
      <div class="tecnm-modal-footer">
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          :disabled="isDisapproving"
          @click="emit('close')"
        >
          Cancelar
        </button>
        <button
          type="button"
          class="tecnm-btn tecnm-btn-warning"
          :disabled="mutationPending || isDisapproving || !comments.trim()"
          @click="emit('confirm')"
        >
          {{ isDisapproving ? 'Procesando...' : 'Confirmar Desaprobación' }}
        </button>
      </div>
    </div>
  </div>
</template>
