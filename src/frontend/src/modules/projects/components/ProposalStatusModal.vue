<script setup lang="ts">
import type { ProposalItem } from '../composables/useProjectProposals'

defineProps<{
  isOpen: boolean
  project: ProposalItem | null
  targetStatus: string
  comments: string
  isChanging: boolean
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
    id="changeStatusModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    style="z-index: 1070;"
    @click.self="emit('close')"
  >
    <div class="modal-card" style="max-width: 600px; width: 95vw;">
      <div class="modal-header">
        <h3 class="modal-title">Regresar a Revisión / En Observación</h3>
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
          Seleccione el estado de retorno para el anteproyecto <strong>{{ project.title }}</strong>:
        </p>

        <div class="tecnm-form-group">
          <label class="tecnm-field-label">Acción a realizar *</label>
          <div style="display: flex; flex-direction: column; gap: 0.75rem; margin-top: 0.5rem;">
            <label style="display: flex; align-items: flex-start; gap: 0.5rem; cursor: pointer;">
              <input
                :checked="targetStatus === 'under_review'"
                type="radio"
                value="under_review"
                style="margin-top: 0.2rem;"
                @change="emit('update:targetStatus', 'under_review')"
              />
              <div>
                <strong>Regresar a Revisión</strong>
                <div style="font-size: 0.8rem; color: var(--color-text-secondary);">
                  Pone el anteproyecto en estado de revisión para que la jefatura/coordinación lo dictamine nuevamente. El alumno NO tiene que volver a enviar la solicitud.
                </div>
              </div>
            </label>
            <label style="display: flex; align-items: flex-start; gap: 0.5rem; cursor: pointer;">
              <input
                :checked="targetStatus === 'rejected'"
                type="radio"
                value="rejected"
                style="margin-top: 0.2rem;"
                @change="emit('update:targetStatus', 'rejected')"
              />
              <div>
                <strong>Poner en Observación (Solicitar Correcciones)</strong>
                <div style="font-size: 0.8rem; color: var(--color-text-secondary);">
                  Envía observaciones técnicas al residente para que realice las correcciones y presione el botón "Ya atendí las observaciones" para devolverlo a revisión.
                </div>
              </div>
            </label>
          </div>
        </div>

        <div class="tecnm-form-group" style="margin-top: 1rem;">
          <label for="changeStatusComments" class="tecnm-field-label">
            Observaciones o Motivo {{ targetStatus === 'rejected' ? '*' : '(Opcional)' }}
          </label>
          <textarea
            id="changeStatusComments"
            :value="comments"
            class="tecnm-form-control"
            rows="4"
            :placeholder="targetStatus === 'rejected' ? 'Ingrese detalladamente las correcciones técnicas u observaciones que el alumno debe atender...' : 'Motivo opcional del retorno a revisión...'"
            :disabled="isChanging"
            @input="emit('update:comments', ($event.target as HTMLTextAreaElement).value)"
          ></textarea>
        </div>
      </div>
      <div class="tecnm-modal-footer">
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          :disabled="isChanging"
          @click="emit('close')"
        >
          Cancelar
        </button>
        <button
          type="button"
          class="tecnm-btn tecnm-btn-warning"
          :disabled="mutationPending || isChanging"
          @click="emit('confirm')"
        >
          {{ isChanging ? 'Aplicando...' : 'Confirmar Cambio de Estado' }}
        </button>
      </div>
    </div>
  </div>
</template>
