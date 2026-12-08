<script setup lang="ts">
import TecnmAutocomplete from '@/shared/components/TecnmAutocomplete.vue'
import {
  documentTypeLabels,
  formatTecNMDate,
  isDeadlinePassed,
  getDeadlineStatus,
} from '@/modules/documents/composables/useDocumentsModule'

defineProps<{
  isOpen: boolean
  mutationPending: boolean
  isSubmitting: boolean
  uploadForm: { projectId: number | string | null; documentType: string; file: File | null }
  uploadInitialProject: any
  uploadPreviewUrl: string | null
  uploadPreviewType: string
  isAccreditationProject: boolean
  isProjectApproved: boolean
  isStaff: boolean
  isStudent: boolean
  hasCartaAceptacion: boolean
  advanceOptionsList: number[]
  nextAdvanceNumber: number
  nextAdvanceLabel: string
  studentDeadlineInfo: any
  hasMinAdvances: boolean
  activeAdvancesCount: number
  hasApprovedFormato29: boolean
  hasApprovedFormato29v2: boolean
  hasApprovedFormato30: boolean
  hasApprovedCartaTerminacion: boolean
  canUploadProyectoFinal: boolean
}>()

const emit = defineEmits<{
  close: []
  submit: []
  'file-selected': [e: Event]
}>()
</script>

<template>
  <div
    id="uploadModal"
    class="modal-backdrop"
    :class="{ active: isOpen }"
    aria-modal="true"
    role="dialog"
  >
    <div class="modal-card">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">Subir Documento al Expediente</h3>
        <button
          id="closeUploadModalBtn"
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <form id="uploadDocumentForm" :aria-busy="mutationPending" @submit.prevent="emit('submit')">
        <div class="tecnm-form-group">
          <label for="uploadProjectId" class="tecnm-label">Proyecto Destino *</label>
          <div id="uploadProjectAutocompleteWrapper">
            <TecnmAutocomplete
              v-model="uploadForm.projectId"
              endpoint="/v1/projects"
              global-search-source="PROJECTS"
              placeholder="Buscar anteproyecto por título o estudiante..."
              :initial-item="uploadInitialProject || undefined"
            />
          </div>
        </div>

        <div class="tecnm-form-group">
          <label for="uploadDocumentType" class="tecnm-label">Tipo de Documento *</label>
          <select
            id="uploadDocumentType"
            v-model="uploadForm.documentType"
            class="tecnm-form-control"
            required
          >
            <option value="">-- Seleccionar Tipo --</option>
            <option
              v-if="isAccreditationProject && (!isProjectApproved || isStaff)"
              value="constancia_acreditacion"
            >
              Diploma / Constancia de Acreditación (InnovaTecNM / HackaTec)
            </option>
            <option v-if="!isAccreditationProject" value="carta_aceptacion">
              Carta de Aceptación / Aprobación *
            </option>
            <template v-if="(hasCartaAceptacion || isAccreditationProject) && (isProjectApproved || isStaff)">
              <template v-if="!isStudent">
                <option
                  v-for="advNum in advanceOptionsList"
                  :key="`adv_opt_${advNum}`"
                  :value="`avance_${advNum}`"
                >
                  {{ documentTypeLabels[`avance_${advNum}`] }}
                </option>
              </template>
              <template v-else>
                <option
                  v-if="nextAdvanceNumber === 1 || studentDeadlineInfo.canUploadSecondPhase"
                  :value="`avance_${nextAdvanceNumber}`"
                >
                  {{ nextAdvanceLabel }}
                </option>
              </template>
            </template>
            <option
              v-if="(hasCartaAceptacion || isAccreditationProject) && (isProjectApproved || isStaff) && (!isStudent || !studentDeadlineInfo.isDocumentBlocked || (studentDeadlineInfo.isDocumentBlocked && studentDeadlineInfo.formato29Status !== 'approved'))"
              value="formato_29"
            >
              Formato 29 (Primer Seguimiento)
            </option>
            <option
              v-if="(hasCartaAceptacion || isAccreditationProject) && (isProjectApproved || isStaff) && (!isStudent || studentDeadlineInfo.canUploadSecondPhase) && (!isStudent || !studentDeadlineInfo.isDocumentBlocked || (studentDeadlineInfo.isDocumentBlocked && studentDeadlineInfo.formato29Status === 'approved'))"
              value="formato_29v2"
            >
              Formato 29 (Segundo Seguimiento)
            </option>
            <option
              v-if="(hasCartaAceptacion || isAccreditationProject) && (isProjectApproved || isStaff) && (!isStudent || studentDeadlineInfo.canUploadSecondPhase) && (!isStudent || !studentDeadlineInfo.isDocumentBlocked || (studentDeadlineInfo.isDocumentBlocked && studentDeadlineInfo.formato29Status === 'approved'))"
              value="formato_30"
            >
              Formato 30 (Evaluación Final)
            </option>
            <option
              v-if="(hasCartaAceptacion || isAccreditationProject) && (isProjectApproved || isStaff)"
              value="carta_terminacion"
            >
              Carta de Terminación de la Empresa
            </option>
            <option
              v-if="(hasCartaAceptacion || isAccreditationProject) && (isProjectApproved || isStaff)"
              value="proyecto_final"
            >
              Reporte de Proyecto Final
            </option>
            <option v-if="isStaff" value="dictamen">Dictamen de Aprobación</option>
            <option v-if="isStaff" value="otro">Otro / Evidencia Adicional</option>
          </select>

          <div
            v-if="isStudent && studentDeadlineInfo.isDocumentBlocked"
            style="margin-top: 0.5rem; padding: 0.5rem 0.75rem; background: var(--color-danger-bg); border: 1px solid var(--color-danger-border); border-radius: 4px; color: var(--color-danger-text); font-size: 0.85rem;"
          >
            <strong>Atención:</strong> Acceso restringido por fecha límite vencida. Únicamente puede cargar y entregar los formatos oficiales pendientes ({{ studentDeadlineInfo.formato29Status !== 'approved' ? 'Formato 29' : 'Formato 29v2 y Formato 30' }}).
          </div>

          <small
            v-if="isStudent && !studentDeadlineInfo.canUploadSecondPhase && !studentDeadlineInfo.isDocumentBlocked"
            class="tecnm-form-hint"
            style="color: var(--tecnm-gray-600); margin-top: 0.35rem; display: block;"
          >
            * Los formatos de segunda fase (Avances subsecuentes, Formato 29v2 y Formato 30) se habilitarán únicamente una vez que su primer Formato 29 sea validado y aprobado por la Coordinación.
          </small>

          <div
            v-if="uploadForm.documentType === 'proyecto_final'"
            class="tecnm-card"
            style="margin-top: 0.5rem; padding: 0.6rem 0.8rem; background: var(--color-bg-light); border-left: 4px solid var(--tecnm-blue-primary);"
          >
            <div style="font-size: 0.875rem; margin-bottom: 0.35rem;">
              <strong>Requisitos para entrega de Proyecto Final:</strong>
            </div>
            <ul style="margin: 0; padding-left: 1.2rem; font-size: 0.825rem; list-style-type: none;">
              <li :style="{ color: hasMinAdvances ? 'var(--color-success-text)' : 'var(--color-danger-text)' }">
                {{ hasMinAdvances ? '✓' : '✗' }} Mínimo 2 Avances de Residencia registrados (actuales: {{ activeAdvancesCount }})
              </li>
              <li :style="{ color: hasApprovedFormato29 ? 'var(--color-success-text)' : 'var(--color-danger-text)' }">
                {{ hasApprovedFormato29 ? '✓' : '✗' }} Formato 29 (Primer Seguimiento)
              </li>
              <li :style="{ color: hasApprovedFormato29v2 ? 'var(--color-success-text)' : 'var(--color-danger-text)' }">
                {{ hasApprovedFormato29v2 ? '✓' : '✗' }} Formato 29 (Segundo Seguimiento)
              </li>
              <li :style="{ color: hasApprovedFormato30 ? 'var(--color-success-text)' : 'var(--color-danger-text)' }">
                {{ hasApprovedFormato30 ? '✓' : '✗' }} Formato 30 (Evaluación Final)
              </li>
              <li :style="{ color: hasApprovedCartaTerminacion ? 'var(--color-success-text)' : 'var(--color-danger-text)' }">
                {{ hasApprovedCartaTerminacion ? '✓' : '✗' }} Carta de Terminación de la Empresa
              </li>
            </ul>
            <small v-if="!canUploadProyectoFinal" style="color: var(--color-danger-text); display: block; margin-top: 0.35rem; font-weight: 500;">
              No puede entregar el Proyecto Final hasta que todos los formatos previos estén validados y aprobados.
            </small>
          </div>

          <div
            v-if="uploadForm.documentType && uploadForm.documentType.startsWith('avance_')"
            class="tecnm-card"
            style="margin-top: 0.5rem; padding: 0.6rem 0.8rem; background: var(--color-success-bg); border-left: 4px solid var(--color-success-strong);"
          >
            <div style="font-size: 0.85rem; color: var(--color-success-text);">
              <strong>Nota:</strong> Los avances de residencia son evaluados y calificados de manera exclusiva por su Asesor(a) asignado(a).
            </div>
          </div>

          <div
            v-if="uploadForm.documentType === 'formato_29v2' || uploadForm.documentType === 'formato_30' || (uploadForm.documentType && uploadForm.documentType.startsWith('avance_') && uploadForm.documentType !== 'avance_1')"
            class="tecnm-card"
            style="margin-top: 0.5rem; padding: 0.6rem 0.8rem; background: var(--color-info-bg); border-left: 4px solid var(--tecnm-blue-primary);"
          >
            <div style="font-size: 0.85rem; color: var(--color-primary-text);">
              <strong>Asesorías requeridas:</strong> Debe haber asistido a las sesiones de asesoría con su asesor(a) antes de cargar los formatos de entrega subsecuente.
            </div>
          </div>

          <div
            v-if="uploadForm.documentType === 'formato_29' && studentDeadlineInfo.formato29Deadline"
            class="tecnm-card"
            style="margin-top: 0.5rem; padding: 0.6rem 0.8rem; background: var(--color-bg-light); border-left: 4px solid var(--tecnm-blue-primary);"
          >
            <div style="display: flex; justify-content: space-between; align-items: center; font-size: 0.875rem;">
              <strong>Fecha Límite Formato 29:</strong>
              <span
                class="tecnm-badge"
                :class="isDeadlinePassed(studentDeadlineInfo.formato29Deadline) ? 'tecnm-badge-danger' : 'tecnm-badge-info'"
              >
                {{ formatTecNMDate(studentDeadlineInfo.formato29Deadline) }} ({{ getDeadlineStatus(studentDeadlineInfo.formato29Deadline) }})
              </span>
            </div>
            <p v-if="studentDeadlineInfo.formato29RejectionReason" style="margin: 0.35rem 0 0 0; color: var(--color-danger-text); font-size: 0.825rem;">
              <strong>Corrección solicitada por coordinación:</strong> {{ studentDeadlineInfo.formato29RejectionReason }}
            </p>
          </div>

          <div
            v-else-if="(uploadForm.documentType === 'formato_29v2' || uploadForm.documentType === 'formato_30') && studentDeadlineInfo.formato30Deadline"
            class="tecnm-card"
            style="margin-top: 0.5rem; padding: 0.6rem 0.8rem; background: var(--color-bg-light); border-left: 4px solid var(--tecnm-gold-accent);"
          >
            <div style="display: flex; justify-content: space-between; align-items: center; font-size: 0.875rem;">
              <strong>Fecha Límite Entrega Final (29v2 y 30):</strong>
              <span
                class="tecnm-badge"
                :class="isDeadlinePassed(studentDeadlineInfo.formato30Deadline) ? 'tecnm-badge-danger' : 'tecnm-badge-info'"
              >
                {{ formatTecNMDate(studentDeadlineInfo.formato30Deadline) }} ({{ getDeadlineStatus(studentDeadlineInfo.formato30Deadline) }})
              </span>
            </div>
            <p
              v-if="uploadForm.documentType === 'formato_29v2' && studentDeadlineInfo.formato29V2RejectionReason"
              style="margin: 0.35rem 0 0 0; color: var(--color-danger-text); font-size: 0.825rem;"
            >
              <strong>Corrección solicitada (Formato 29v2):</strong> {{ studentDeadlineInfo.formato29V2RejectionReason }}
            </p>
            <p
              v-if="uploadForm.documentType === 'formato_30' && studentDeadlineInfo.formato30RejectionReason"
              style="margin: 0.35rem 0 0 0; color: var(--color-danger-text); font-size: 0.825rem;"
            >
              <strong>Corrección solicitada (Formato 30):</strong> {{ studentDeadlineInfo.formato30RejectionReason }}
            </p>
          </div>
        </div>

        <div class="tecnm-form-group">
          <label for="documentFile" class="tecnm-label">Archivo PDF, Word (.doc, .docx) o Imagen (Hasta 5MB) *</label>
          <input
            id="documentFile"
            type="file"
            class="tecnm-form-control"
            accept=".pdf,.jpg,.jpeg,.png,.doc,.docx,application/pdf,application/msword,application/vnd.openxmlformats-officedocument.wordprocessingml.document,image/jpeg,image/png"
            required
            @change="(e) => emit('file-selected', e)"
          />
          <span class="tecnm-form-hint">Formatos permitidos: PDF, Word (.docx, .doc), JPG o PNG de hasta 5MB.</span>
        </div>

        <div
          v-if="uploadPreviewUrl"
          id="uploadPreviewContainer"
          class="document-preview-container document-preview-compact"
          style="margin-bottom: 1rem; border: 1px solid var(--tecnm-gray-200); border-radius: var(--tecnm-radius-md); overflow: hidden; max-height: 250px; text-align: center;"
        >
          <img
            v-if="uploadPreviewType === 'image'"
            :src="uploadPreviewUrl"
            alt="Vista previa del archivo seleccionado"
            style="max-width: 100%; max-height: 240px; object-fit: contain;"
          />
          <div
            v-else-if="uploadPreviewType === 'word'"
            style="padding: 2rem 1rem; background-color: var(--color-bg-light); display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 0.5rem;"
          >
            <span style="font-size: 2.5rem;">📄</span>
            <strong style="color: var(--color-text-primary);">Documento de Microsoft Word preparado</strong>
            <span style="font-size: 0.85rem; color: var(--color-gray-600);">{{ uploadForm.file?.name }} ({{ Math.round((uploadForm.file?.size || 0)/1024) }} KB)</span>
          </div>
          <embed
            v-else
            :src="uploadPreviewUrl"
            type="application/pdf"
            style="width: 100%; height: 240px; border: none;"
          />
        </div>

        <div class="tecnm-modal-footer">
          <button
            id="cancelUploadBtn"
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            @click="emit('close')"
          >
            Cancelar
          </button>
          <button
            id="submitUploadBtn"
            type="submit"
            class="tecnm-btn tecnm-btn-primary"
            :disabled="mutationPending || isSubmitting || (uploadForm.documentType === 'proyecto_final' && !canUploadProyectoFinal)"
          >
            {{ isSubmitting ? 'Subiendo...' : 'Subir Documento' }}
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
