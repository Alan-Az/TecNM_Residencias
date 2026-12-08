<script setup lang="ts">
import TecnmAutocomplete from '@/shared/components/TecnmAutocomplete.vue'
import { documentTypeLabels } from '@/modules/documents/composables/useDocumentsModule'

defineProps<{
  isOpen: boolean
  mutationPending: boolean
  isSubmitting: boolean
  statusForm: {
    id: number | null
    typeLabel: string
    fileName: string
    documentType: string
    status: string
    rejectionReason: string
  }
  previewObjectUrl: string | null
  isStaff: boolean
  advanceOptionsList: number[]
  canAssignAdvisor: boolean
  currentProject: any
  currentAdvisorLoad: number | null
  initialAdvisorItem: any
  selectedAdvisorCandidate: any
  isAssigningAdvisor: boolean
}>()

const selectedAdvisorId = defineModel<number | string | null>('selectedAdvisorId', { default: null })

const emit = defineEmits<{
  close: []
  save: []
  download: [doc: { id: number | null; fileName: string }]
  'assign-advisor': []
  'select-advisor-candidate': [item: any]
}>()
</script>

<template>
  <div
    id="statusModal"
    class="modal-backdrop"
    :class="{ active: isOpen }"
    aria-modal="true"
    role="dialog"
  >
    <div class="modal-card">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">
          Revisar Documento #<span id="statusDocId">{{ statusForm.id }}</span>
        </h3>
        <button
          id="closeStatusModalBtn"
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <div>
        <p><strong>Tipo:</strong> <span id="statusDocType">{{ statusForm.typeLabel }}</span></p>
        <p><strong>Archivo:</strong> <span id="statusDocName">{{ statusForm.fileName }}</span></p>

        <div
          v-if="previewObjectUrl"
          id="statusPreviewContainer"
          class="document-preview-container document-preview-compact"
          style="margin-bottom: 1rem; border: 1px solid var(--tecnm-gray-200); border-radius: var(--tecnm-radius-md); overflow: hidden; min-height: 120px; max-height: 220px; text-align: center; display: flex; align-items: center; justify-content: center;"
        >
          <img
            v-if="statusForm.fileName?.toLowerCase().endsWith('.png') || statusForm.fileName?.toLowerCase().endsWith('.jpg') || statusForm.fileName?.toLowerCase().endsWith('.jpeg')"
            :src="previewObjectUrl"
            alt="Vista previa del documento"
            style="max-width: 100%; max-height: 190px; object-fit: contain;"
          />
          <div
            v-else-if="statusForm.fileName?.toLowerCase().endsWith('.doc') || statusForm.fileName?.toLowerCase().endsWith('.docx')"
            style="padding: 1.5rem 1rem; display: flex; flex-direction: column; align-items: center; gap: 0.5rem;"
          >
            <span style="font-size: 2rem;">📄</span>
            <strong style="font-size: 0.9rem;">Documento de Word</strong>
            <button
              type="button"
              class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
              @click="emit('download', { id: statusForm.id, fileName: statusForm.fileName })"
            >
              📥 Descargar para Evaluar
            </button>
          </div>
          <embed
            v-else
            :src="previewObjectUrl"
            type="application/pdf"
            style="width: 100%; height: 190px; border: none;"
          />
        </div>

        <div v-if="isStaff" class="tecnm-form-group">
          <label for="statusDocTypeSelect" class="tecnm-label">Tipo de Documento / Reclasificación</label>
          <select
            id="statusDocTypeSelect"
            v-model="statusForm.documentType"
            class="tecnm-form-control"
          >
            <option value="carta_aceptacion">Carta de Aceptación / Aprobación</option>
            <option value="dictamen">Dictamen de Aprobación</option>
            <option value="solicitud">Solicitud de Residencia</option>
            <option value="constancia_acreditacion">Constancia de Acreditación (InnovaTec/HackaTec)</option>
            <option
              v-for="advNum in advanceOptionsList"
              :key="`reclass_adv_${advNum}`"
              :value="`avance_${advNum}`"
            >
              {{ documentTypeLabels[`avance_${advNum}`] }}
            </option>
            <option value="formato_29">Formato 29 (Primer Seguimiento)</option>
            <option value="formato_29v2">Formato 29 (Segundo Seguimiento)</option>
            <option value="formato_30">Formato 30 (Evaluación Final)</option>
            <option value="carta_terminacion">Carta de Terminación de la Empresa</option>
            <option value="proyecto_final">Reporte de Proyecto Final</option>
            <option value="otro">Otro / Evidencia</option>
          </select>
          <small class="tecnm-form-hint" style="color: var(--tecnm-gray-600); margin-top: 0.25rem; display: block;">
            Permite corregir el tipo si el alumno subió un formato bajo una categoría equivocada (ej. Dictamen en vez de Carta de Aceptación).
          </small>
        </div>

        <div class="tecnm-form-group">
          <label for="statusSelect" class="tecnm-label">Estado del Documento *</label>
          <select
            id="statusSelect"
            v-model="statusForm.status"
            class="tecnm-form-control"
          >
            <option value="approved">Aprobado</option>
            <option value="rejected">Rechazado</option>
            <option value="under_review">En Revisión</option>
          </select>
        </div>

        <div
          v-if="statusForm.status === 'rejected'"
          id="rejectionReasonGroup"
          class="tecnm-form-group"
        >
          <label for="rejectionReasonInput" class="tecnm-label">Motivo del Rechazo / Observaciones</label>
          <textarea
            id="rejectionReasonInput"
            v-model="statusForm.rejectionReason"
            class="tecnm-form-control"
            rows="3"
            placeholder="Detalle los motivos por los que el documento fue rechazado..."
          ></textarea>
        </div>

        <div
          v-if="canAssignAdvisor && currentProject && (statusForm.typeLabel?.includes('Carta de Aceptación') || statusForm.typeLabel?.includes('Aprobación'))"
          class="tecnm-card"
          style="margin-top: 1rem; padding: 0.75rem 1rem; background: var(--color-bg-light); border: 1px solid var(--tecnm-border-color); border-radius: var(--tecnm-radius-md);"
        >
          <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.5rem; flex-wrap: wrap; gap: 0.25rem;">
            <span style="font-weight: 600; font-size: 0.88rem; color: var(--tecnm-blue-primary);">
              Asignación de Asesor Académico
            </span>
            <span v-if="currentProject.advisorName && currentAdvisorLoad !== null" class="tecnm-badge tecnm-badge-info" style="font-size: 0.75rem;">
              Carga actual: {{ currentAdvisorLoad }} alumno{{ currentAdvisorLoad === 1 ? '' : 's' }}
            </span>
          </div>
          <p style="font-size: 0.78rem; margin-bottom: 0.5rem;" class="tecnm-text-muted">
            Al validar este documento oficial de empresa, puede asignar o ratificar al asesor de este residente:
          </p>
          <div style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
            <div style="flex: 1; min-width: 220px;">
              <TecnmAutocomplete
                v-model="selectedAdvisorId"
                endpoint="/v1/advisors"
                global-search-source="ADVISORS"
                placeholder="Buscar docente asesor..."
                :initial-item="initialAdvisorItem || undefined"
                @select="(item: any) => emit('select-advisor-candidate', item)"
                @clear="emit('select-advisor-candidate', null)"
              />
            </div>
            <button
              type="button"
              class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
              :disabled="mutationPending || isAssigningAdvisor || !selectedAdvisorId || Number(selectedAdvisorId) === Number(currentProject.advisorId)"
              @click="emit('assign-advisor')"
            >
              {{ currentProject.advisorName ? 'Cambiar Asesor' : 'Asignar Asesor' }}
            </button>
          </div>
          <div
            v-if="selectedAdvisorCandidate && (selectedAdvisorCandidate.assignedStudentsCount !== undefined || selectedAdvisorCandidate.assigned_students_count !== undefined)"
            class="tecnm-text-muted"
            style="margin-top: 0.35rem; font-size: 0.78rem;"
          >
            <span>Carga docente del seleccionado: </span>
            <strong style="color: var(--tecnm-blue-primary);">
              {{ selectedAdvisorCandidate.assignedStudentsCount ?? selectedAdvisorCandidate.assigned_students_count }} alumnos asignados
            </strong>
          </div>
        </div>
      </div>

      <div class="tecnm-modal-footer">
        <button
          id="cancelStatusBtn"
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="emit('close')"
        >
          Cancelar
        </button>
        <button
          id="saveStatusBtn"
          type="button"
          class="tecnm-btn tecnm-btn-success"
          :disabled="mutationPending || isSubmitting"
          @click="emit('save')"
        >
          {{ isSubmitting ? 'Guardando...' : 'Guardar Estado' }}
        </button>
      </div>
    </div>
  </div>
</template>
