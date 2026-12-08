<script setup lang="ts">
import TecnmAutocomplete from '@/shared/components/TecnmAutocomplete.vue'
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import { PRINTABLE_STATUSES, type ProjectDocItem, type ProjectItem } from '../composables/useProjectReview'

defineProps<{
  isOpen: boolean
  project: ProjectItem | null
  reviewComments: string
  selectedAdvisorId: string | number
  initialReviewAdvisor: Record<string, any> | null
  currentAdvisorLoad: number | null
  selectedAdvisorCandidate: Record<string, any> | null
  accreditationDocs: ProjectDocItem[]
  activeAccreditationDocId: number | null
  cartaAceptacionDoc: ProjectDocItem | null
  isCartaInlineVisible: boolean
  inlineCartaUrl: string | null
  inlineCartaLoading: boolean
  inlineCartaError: string | null
  isAccreditationInlineVisible: boolean
  inlineAccreditationUrl: string | null
  inlineAccreditationLoading: boolean
  inlineAccreditationError: string | null
  isSubmitting: boolean
  mutationPending: boolean
  canAssignAdvisor: boolean
  hasAcceptanceOrAccreditationLetter: boolean
  isAdmin: boolean
  isReadOnly: boolean
  isCareerHead: boolean
  isCoordinator: boolean
  isVinculacion: boolean
  isAccreditation: boolean
  accreditationBadgeLabel: string
  isDictaminable: boolean
  formatTecNMDate: (iso?: string | null) => string
}>()

const emit = defineEmits<{
  close: []
  'update:reviewComments': [value: string]
  'update:selectedAdvisorId': [value: string | number]
  'update:selectedAdvisorCandidate': [value: Record<string, any> | null]
  assignAdvisor: []
  toggleInlineAccreditation: [doc?: ProjectDocItem | null]
  toggleInlineCarta: []
  downloadDoc: [doc: ProjectDocItem, defaultFileName: string]
  softDelete: []
  downloadPdf: [project: ProjectItem]
  openDisapprove: []
  validateAccreditation: [approved: boolean, denied?: boolean]
  reject: []
  approve: []
}>()

function isImageDoc(fileName?: string) {
  const lower = (fileName || '').toLowerCase()
  return lower.endsWith('.png') || lower.endsWith('.jpg') || lower.endsWith('.jpeg')
}
</script>

<template>
  <div
    v-if="isOpen && project"
    id="reviewModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal-card modal-card-wide">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">
          {{ isAccreditation ? 'Revisión de Acreditación (' + accreditationBadgeLabel + ')' : 'Detalle de Solicitud de Anteproyecto' }}
          <span id="modalProjectId" style="display: none;">{{ project.id }}</span>
        </h3>
        <button
          id="closeModalBtn"
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <div>
        <!-- Estado y Datos Generales -->
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: var(--tecnm-spacing-md);">
          <div>
            <h4 class="tecnm-field-label" style="margin-bottom: 0.25rem;">Estudiante Residente</h4>
            <p id="modalStudentName" class="tecnm-field-value tecnm-field-value-emphasis" style="margin-bottom: 0;">
              {{ project.studentName || '—' }} <span v-if="project.studentControlNumber" class="tecnm-text-muted">({{ project.studentControlNumber }})</span>
            </p>
          </div>
          <div>
            <TecnmBadge :status="project.status" />
          </div>
        </div>

        <h4 class="tecnm-field-label">
          {{ isAccreditation ? 'Nombre del Proyecto o Solución (Evento)' : 'Título del Proyecto' }}
        </h4>
        <p id="modalProjectTitle" class="tecnm-field-value tecnm-field-value-emphasis">
          {{ project.title }}
        </p>

        <!-- Datos de Empresa/Institución y Asignación de Asesor Interno -->
        <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 1rem; margin-bottom: var(--tecnm-spacing-md);">
          <div>
            <h4 class="tecnm-field-label">
              {{ isAccreditation ? 'Institución / Certamen' : 'Empresa Receptora' }}
            </h4>
            <p class="tecnm-field-value">
              {{ project.companyName || (isAccreditation ? 'INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA' : '—') }}
            </p>
          </div>
          <div>
            <h4 class="tecnm-field-label">Asesor Interno Asignado</h4>
            <div style="display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; margin-bottom: 0.35rem;">
              <span v-if="project.advisorName" class="tecnm-badge tecnm-badge-success" style="font-size: 0.85rem;">
                {{ project.advisorName }}
              </span>
              <span v-else class="tecnm-badge tecnm-badge-warning" style="font-size: 0.85rem;">
                Pendiente de asignación
              </span>
              <span
                v-if="project.advisorName && currentAdvisorLoad !== null"
                class="tecnm-badge tecnm-badge-info"
                style="font-size: 0.78rem;"
                title="Alumnos actualmente asignados a este asesor"
              >
                {{ currentAdvisorLoad }} alumno{{ currentAdvisorLoad === 1 ? '' : 's' }} asignado{{ currentAdvisorLoad === 1 ? '' : 's' }}
              </span>
            </div>

            <div
              v-if="canAssignAdvisor && (cartaAceptacionDoc || accreditationDocs.length > 0) && !['completed', 'cancelled'].includes((project.status || '').toLowerCase())"
              style="margin-top: 0.5rem;"
            >
              <div style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                <div style="flex: 1; min-width: 220px;">
                  <TecnmAutocomplete
                    :model-value="selectedAdvisorId"
                    endpoint="/v1/advisors"
                    global-search-source="ADVISORS"
                    placeholder="Buscar asesor académico por nombre..."
                    :initial-item="initialReviewAdvisor || undefined"
                    @update:model-value="val => emit('update:selectedAdvisorId', val)"
                    @select="item => emit('update:selectedAdvisorCandidate', item)"
                    @clear="emit('update:selectedAdvisorCandidate', null)"
                  />
                </div>
                <button
                  type="button"
                  class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
                  :disabled="mutationPending || isSubmitting || !selectedAdvisorId || Number(selectedAdvisorId) === Number(project.advisorId)"
                  @click="emit('assignAdvisor')"
                >
                  {{ project.advisorName ? 'Cambiar Asesor' : 'Asignar Asesor' }}
                </button>
              </div>
              <div
                v-if="selectedAdvisorCandidate && (selectedAdvisorCandidate.assignedStudentsCount !== undefined || selectedAdvisorCandidate.assigned_students_count !== undefined)"
                class="tecnm-text-muted"
                style="margin-top: 0.35rem; font-size: 0.8rem;"
              >
                <span>Carga docente del seleccionado: </span>
                <strong style="color: var(--tecnm-blue-primary);">
                  {{ selectedAdvisorCandidate.assignedStudentsCount ?? selectedAdvisorCandidate.assigned_students_count }} alumnos asignados
                </strong>
              </div>
            </div>
            <div
              v-else-if="canAssignAdvisor && !cartaAceptacionDoc && accreditationDocs.length === 0 && !['completed', 'cancelled'].includes((project.status || '').toLowerCase())"
              class="tecnm-text-muted"
              style="margin-top: 0.35rem; font-size: 0.75rem;"
            >
              <em>La asignación se habilitará al contar con la carta de aceptación o diploma.</em>
            </div>
          </div>
        </div>

        <!-- SECCIÓN ESPECIAL ACREDITACIÓN INNOVATECNM NACIONAL -->
        <template v-if="isAccreditation">
          <div class="tecnm-alert tecnm-alert-info" style="margin-bottom: 1rem;">
            <strong>Modalidad de Acreditación ({{ accreditationBadgeLabel }}):</strong>
            El residente tramitó su acreditación mediante certamen nacional. Al validar la constancia oficial, el anteproyecto quedará aprobado para proceder con la asignación de asesor académico y entrega ordinaria de formatos.
          </div>

          <div class="tecnm-card" style="margin-bottom: 1.25rem; border: 1px solid var(--tecnm-border-color);">
            <div class="tecnm-card-header" style="background: var(--color-bg-light); padding: 0.75rem 1rem;">
              <h4 class="tecnm-card-title" style="font-size: 0.95rem; margin: 0;">
                Diploma(s) / Constancia Oficial de InnovaTecNM
              </h4>
            </div>
            <div class="tecnm-card-body" style="padding: 1rem;">
              <div v-if="accreditationDocs.length > 0" style="display: flex; flex-direction: column; gap: 0.75rem;">
                <div
                  v-for="(doc, idx) in accreditationDocs"
                  :key="doc.id || idx"
                  class="tecnm-d-flex tecnm-justify-between tecnm-align-center"
                  style="gap: 1rem; flex-wrap: wrap; padding-bottom: 0.75rem;"
                  :style="idx < accreditationDocs.length - 1 ? 'border-bottom: 1px solid var(--tecnm-border-color);' : ''"
                >
                  <div>
                    <div style="font-weight: 600; color: var(--tecnm-blue-primary);">
                      {{ doc.fileName }}
                    </div>
                    <div class="tecnm-text-sub" style="font-size: 0.8rem;">
                      Subido: {{ formatTecNMDate(doc.uploadedAt) }} &bull; Estado: <TecnmBadge :status="doc.status" />
                    </div>
                  </div>
                  <div style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-sm"
                      :class="isAccreditationInlineVisible && activeAccreditationDocId === doc.id ? 'tecnm-btn-outline' : 'tecnm-btn-primary'"
                      @click="emit('toggleInlineAccreditation', doc)"
                    >
                      <span v-if="isAccreditationInlineVisible && activeAccreditationDocId === doc.id">✕ Ocultar Diploma</span>
                      <span v-else>👁️ Ver Diploma</span>
                    </button>
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="emit('downloadDoc', doc, doc.fileName || 'Diploma_InnovaTec.pdf')"
                      title="Descargar archivo físico"
                    >
                      📥 Descargar
                    </button>
                  </div>
                </div>
              </div>
              <div v-else class="tecnm-text-muted" style="font-size: 0.875rem;">
                No se encontró archivo de diploma o constancia cargado en el expediente.
              </div>

              <div
                v-if="isAccreditationInlineVisible"
                style="margin-top: 1rem; border-top: 1px dashed var(--tecnm-border-color); padding-top: 1rem;"
              >
                <div v-if="inlineAccreditationLoading" class="tecnm-d-flex tecnm-align-center tecnm-justify-center" style="padding: 2.5rem; gap: 0.75rem; color: var(--tecnm-blue-primary);">
                  <div class="tecnm-spinner"></div>
                  <span style="font-weight: 500; font-size: 0.9rem;">Cargando diploma en pantalla...</span>
                </div>
                <div v-else-if="inlineAccreditationError" class="tecnm-alert tecnm-alert-danger" style="margin-bottom: 0;">
                  {{ inlineAccreditationError }}
                </div>
                <div
                  v-else-if="inlineAccreditationUrl"
                  style="border: 1px solid var(--tecnm-border-color); border-radius: var(--tecnm-radius-md, 6px); overflow: hidden; background: var(--color-preview-bg);"
                >
                  <img
                    v-if="isImageDoc(accreditationDocs.find(d => d.id === activeAccreditationDocId)?.fileName)"
                    :src="inlineAccreditationUrl"
                    alt="Diploma Oficial"
                    style="max-width: 100%; max-height: 600px; display: block; margin: 0 auto; object-fit: contain; background: var(--color-surface-white);"
                  />
                  <iframe
                    v-else
                    :src="inlineAccreditationUrl"
                    title="Diploma Oficial de Acreditación"
                    style="width: 100%; height: 580px; border: none; display: block;"
                  ></iframe>
                </div>
              </div>
            </div>
          </div>
        </template>

        <!-- SECCIÓN ANTEPROYECTO TRADICIONAL -->
        <template v-else>
          <div class="tecnm-card" style="margin-bottom: 1.25rem; border: 1px solid var(--tecnm-border-color);">
            <div class="tecnm-card-header" style="background: var(--color-bg-light); padding: 0.75rem 1rem;">
              <h4 class="tecnm-card-title" style="font-size: 0.95rem; margin: 0;">
                {{ !cartaAceptacionDoc && accreditationDocs.length > 0 ? 'Diploma(s) / Constancia de InnovaTecNM' : 'Carta de Aceptación / Aprobación de la Empresa Receptora' }}
              </h4>
            </div>
            <div class="tecnm-card-body" style="padding: 1rem;">
              <div v-if="!cartaAceptacionDoc && accreditationDocs.length > 0" style="display: flex; flex-direction: column; gap: 0.75rem;">
                <div
                  v-for="(doc, idx) in accreditationDocs"
                  :key="doc.id || idx"
                  class="tecnm-d-flex tecnm-justify-between tecnm-align-center"
                  style="gap: 1rem; flex-wrap: wrap; padding-bottom: 0.75rem;"
                  :style="idx < accreditationDocs.length - 1 ? 'border-bottom: 1px solid var(--tecnm-border-color);' : ''"
                >
                  <div>
                    <div style="font-weight: 600; color: var(--tecnm-blue-primary);">
                      {{ doc.fileName }}
                    </div>
                    <div class="tecnm-text-sub" style="font-size: 0.8rem;">
                      Subido: {{ formatTecNMDate(doc.uploadedAt) }} &bull; Estado: <TecnmBadge :status="doc.status" />
                    </div>
                  </div>
                  <div style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-sm"
                      :class="isAccreditationInlineVisible && activeAccreditationDocId === doc.id ? 'tecnm-btn-outline' : 'tecnm-btn-primary'"
                      @click="emit('toggleInlineAccreditation', doc)"
                    >
                      <span v-if="isAccreditationInlineVisible && activeAccreditationDocId === doc.id">✕ Ocultar Diploma</span>
                      <span v-else>👁️ Ver Diploma</span>
                    </button>
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="emit('downloadDoc', doc, doc.fileName || 'Diploma_InnovaTec.pdf')"
                      title="Descargar archivo físico"
                    >
                      📥 Descargar
                    </button>
                  </div>
                </div>

                <div
                  v-if="isAccreditationInlineVisible"
                  style="margin-top: 1rem; border-top: 1px dashed var(--tecnm-border-color); padding-top: 1rem;"
                >
                  <div v-if="inlineAccreditationLoading" class="tecnm-d-flex tecnm-align-center tecnm-justify-center" style="padding: 2.5rem; gap: 0.75rem; color: var(--tecnm-blue-primary);">
                    <div class="tecnm-spinner"></div>
                    <span style="font-weight: 500; font-size: 0.9rem;">Cargando diploma en pantalla...</span>
                  </div>
                  <div v-else-if="inlineAccreditationError" class="tecnm-alert tecnm-alert-danger" style="margin-bottom: 0;">
                    {{ inlineAccreditationError }}
                  </div>
                  <div
                    v-else-if="inlineAccreditationUrl"
                    style="border: 1px solid var(--tecnm-border-color); border-radius: var(--tecnm-radius-md, 6px); overflow: hidden; background: var(--color-preview-bg);"
                  >
                    <img
                      v-if="isImageDoc(accreditationDocs.find(d => d.id === activeAccreditationDocId)?.fileName)"
                      :src="inlineAccreditationUrl"
                      alt="Diploma Oficial"
                      style="max-width: 100%; max-height: 600px; display: block; margin: 0 auto; object-fit: contain; background: var(--color-surface-white);"
                    />
                    <iframe
                      v-else
                      :src="inlineAccreditationUrl"
                      title="Diploma Oficial de Acreditación"
                      style="width: 100%; height: 580px; border: none; display: block;"
                    ></iframe>
                  </div>
                </div>
              </div>

              <div v-else class="tecnm-d-flex tecnm-justify-between tecnm-align-center" style="gap: 1rem; flex-wrap: wrap;">
                <div>
                  <div style="font-weight: 600; color: var(--tecnm-blue-primary);">
                    Carta de Aceptación Oficial de la Empresa
                  </div>
                  <div v-if="cartaAceptacionDoc" class="tecnm-text-sub" style="font-size: 0.8rem;">
                    {{ cartaAceptacionDoc.fileName }} &bull; Subido: {{ formatTecNMDate(cartaAceptacionDoc.uploadedAt) }} &bull; <TecnmBadge :status="cartaAceptacionDoc.status" />
                  </div>
                  <div v-else class="tecnm-text-muted" style="font-size: 0.8rem;">
                    El estudiante aún no ha adjuntado su carta de aceptación emitida por la empresa receptora.
                  </div>
                </div>
                <div v-if="cartaAceptacionDoc" style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                  <button
                    type="button"
                    class="tecnm-btn tecnm-btn-sm"
                    :class="isCartaInlineVisible ? 'tecnm-btn-outline' : 'tecnm-btn-primary'"
                    @click="emit('toggleInlineCarta')"
                  >
                    <span v-if="isCartaInlineVisible">✕ Ocultar Carta</span>
                    <span v-else>👁️ Ver Carta</span>
                  </button>
                  <button
                    type="button"
                    class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                    @click="emit('downloadDoc', cartaAceptacionDoc, 'Carta_Aceptacion.pdf')"
                    title="Descargar archivo físico"
                  >
                    📥 Descargar
                  </button>
                </div>
                <div v-else style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                  <span class="tecnm-badge tecnm-badge-warning" style="font-size: 0.75rem;">
                    Pendiente de carga
                  </span>
                  <router-link
                    v-if="project?.id"
                    :to="`/documents?projectId=${project.id}`"
                    class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                    title="Ir al Expediente Digital para revisar o convertir documentos cargados"
                  >
                    📁 Ir al Expediente Digital
                  </router-link>
                </div>
              </div>

              <div
                v-if="isCartaInlineVisible && cartaAceptacionDoc"
                style="margin-top: 1rem; border-top: 1px dashed var(--tecnm-border-color); padding-top: 1rem;"
              >
                <div v-if="inlineCartaLoading" class="tecnm-d-flex tecnm-align-center tecnm-justify-center" style="padding: 2.5rem; gap: 0.75rem; color: var(--tecnm-blue-primary);">
                  <div class="tecnm-spinner"></div>
                  <span style="font-weight: 500; font-size: 0.9rem;">Cargando carta de aceptación en pantalla...</span>
                </div>
                <div v-else-if="inlineCartaError" class="tecnm-alert tecnm-alert-danger" style="margin-bottom: 0;">
                  {{ inlineCartaError }}
                </div>
                <div
                  v-else-if="inlineCartaUrl"
                  style="border: 1px solid var(--tecnm-border-color); border-radius: var(--tecnm-radius-md, 6px); overflow: hidden; background: var(--color-preview-bg);"
                >
                  <img
                    v-if="isImageDoc(cartaAceptacionDoc?.fileName)"
                    :src="inlineCartaUrl"
                    alt="Carta de Aceptación Oficial"
                    style="max-width: 100%; max-height: 600px; display: block; margin: 0 auto; object-fit: contain; background: var(--color-surface-white);"
                  />
                  <iframe
                    v-else
                    :src="inlineCartaUrl"
                    title="Carta de Aceptación Oficial de la Empresa"
                    style="width: 100%; height: 580px; border: none; display: block;"
                  ></iframe>
                </div>
              </div>
            </div>
          </div>

          <h4 class="tecnm-field-label">Planteamiento del Problema</h4>
          <p id="modalProblemStatement" class="tecnm-field-value tecnm-field-value-box">
            {{ project.problemStatement }}
          </p>

          <h4 class="tecnm-field-label">Justificación</h4>
          <p id="modalJustification" class="tecnm-field-value tecnm-field-value-box">
            {{ project.justification }}
          </p>

          <h4 class="tecnm-field-label">Objetivo General</h4>
          <p id="modalGeneralObjective" class="tecnm-field-value tecnm-field-value-emphasis">
            {{ project.generalObjective }}
          </p>

          <h4 class="tecnm-field-label">Objetivos Específicos</h4>
          <ul id="modalObjectivesList" class="tecnm-field-list">
            <li v-if="!project.objectives || project.objectives.length === 0">
              Sin objetivos específicos registrados.
            </li>
            <li
              v-for="(obj, idx) in project.objectives"
              v-else
              :key="idx"
            >
              {{ typeof obj === 'string' ? obj : obj.description }}
            </li>
          </ul>
        </template>

        <!-- Bloque de Avisos e Información según el Estado -->
        <template v-if="['approved', 'aprobado', 'in_progress', 'inprogress', 'completed', 'completado'].includes((project.status || '').toLowerCase())">
          <div id="reviewNoticeApproved" class="tecnm-alert tecnm-alert-info">
            Este anteproyecto cuenta con dictamen <strong>APROBADO</strong>. El dictamen técnico es definitivo y el proyecto se encuentra registrado en el expediente institucional de residencias.
          </div>

          <div v-if="project.reviewComments" class="tecnm-form-group">
            <h4 class="tecnm-field-label">Observaciones Registradas en el Dictamen</h4>
            <p class="tecnm-field-value tecnm-field-value-box" style="background-color: var(--color-bg-light);">
              {{ project.reviewComments }}
            </p>
          </div>
        </template>

        <template v-else-if="['rejected', 'rechazado'].includes((project.status || '').toLowerCase())">
          <div id="reviewNoticeRejected" class="tecnm-alert tecnm-alert-warning">
            Se han solicitado correcciones al residente. El dictamen formal queda en pausa en espera de que el estudiante realice los ajustes y reenvíe su anteproyecto a revisión.
          </div>

          <div v-if="project.reviewComments" class="tecnm-form-group">
            <h4 class="tecnm-field-label">Observaciones y Correcciones Requeridas Enviadas</h4>
            <p class="tecnm-field-value tecnm-field-value-box" style="border-left: 4px solid var(--tecnm-warning); background-color: var(--color-warning-bg);">
              {{ project.reviewComments }}
            </p>
          </div>
        </template>

        <template v-else-if="['draft', 'borrador'].includes((project.status || '').toLowerCase())">
          <div id="reviewNoticeDraft" class="tecnm-alert tecnm-alert-secondary">
            Este anteproyecto se encuentra en estado de <strong>Borrador</strong>. El residente aún se encuentra editándolo y no lo ha enviado formalmente a revisión.
          </div>
        </template>

        <template v-else-if="['cancelled', 'cancelado'].includes((project.status || '').toLowerCase())">
          <div id="reviewNoticeCancelled" class="tecnm-alert tecnm-alert-danger">
            Esta solicitud de anteproyecto ha sido <strong>Cancelada</strong>.
          </div>
        </template>

        <template v-else-if="isDictaminable && !isReadOnly">
          <div id="reviewCommentsGroup" class="tecnm-form-group">
            <label for="reviewComments" class="tecnm-label">
              Comentarios u Observaciones del Dictamen *
              <span class="tecnm-text-muted">(Obligatorio si solicita correcciones; opcional para dictamen aprobado)</span>
            </label>
            <textarea
              id="reviewComments"
              :value="reviewComments"
              class="tecnm-form-control"
              rows="3"
              placeholder="Ingrese observaciones técnicas, recomendaciones o motivo del dictamen..."
              :disabled="isSubmitting"
              @input="emit('update:reviewComments', ($event.target as HTMLTextAreaElement).value)"
            ></textarea>
          </div>

          <div v-if="!hasAcceptanceOrAccreditationLetter" class="tecnm-alert tecnm-alert-warning" style="margin-top: 0.75rem;">
            <strong>Requisito Faltante:</strong> El residente aún no cuenta con su <strong>Carta de Aceptación Oficial</strong> registrada. No es posible aprobar el anteproyecto sin este documento.
          </div>
        </template>
      </div>

      <div class="tecnm-modal-footer">
        <button
          v-if="isAdmin && !isReadOnly"
          id="modalSoftDeleteBtn"
          type="button"
          class="tecnm-btn tecnm-btn-danger"
          :disabled="mutationPending || isSubmitting"
          @click="emit('softDelete')"
        >
          Eliminar
        </button>

        <button
          v-if="PRINTABLE_STATUSES.includes((project.status || '').toLowerCase())"
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="emit('downloadPdf', project)"
        >
          Descargar PDF Oficial
        </button>

        <button
          v-if="['approved', 'aprobado', 'in_progress', 'inprogress'].includes((project.status || '').toLowerCase()) && !isReadOnly && !isVinculacion && (isAdmin || isCareerHead || isCoordinator)"
          id="modalDisapproveBtn"
          type="button"
          class="tecnm-btn tecnm-btn-warning"
          :disabled="isSubmitting"
          @click="emit('openDisapprove')"
        >
          Desaprobar Anteproyecto
        </button>

        <template v-if="isAccreditation && isDictaminable && !isReadOnly && !isVinculacion">
          <button
            type="button"
            class="tecnm-btn tecnm-btn-danger"
            :disabled="mutationPending || isSubmitting"
            @click="emit('validateAccreditation', false, true)"
          >
            Denegar Acreditación
          </button>
          <button
            type="button"
            class="tecnm-btn tecnm-btn-warning"
            :disabled="mutationPending || isSubmitting"
            @click="emit('validateAccreditation', false, false)"
          >
            Regresar con Observaciones
          </button>
          <button
            type="button"
            class="tecnm-btn tecnm-btn-success"
            :disabled="mutationPending || isSubmitting || !hasAcceptanceOrAccreditationLetter"
            :title="!hasAcceptanceOrAccreditationLetter ? 'Requiere Constancia de InnovaTecNM para ser aprobado' : 'Validar y Aprobar Anteproyecto'"
            @click="emit('validateAccreditation', true, false)"
          >
            Validar y Aprobar Anteproyecto
          </button>
        </template>

        <template v-else-if="!isAccreditation && isDictaminable && !isReadOnly && !isVinculacion">
          <button
            id="rejectBtn"
            type="button"
            class="tecnm-btn tecnm-btn-warning"
            :disabled="mutationPending || isSubmitting"
            @click="emit('reject')"
          >
            Solicitar Correcciones
          </button>
          <button
            id="approveBtn"
            type="button"
            class="tecnm-btn tecnm-btn-success"
            :disabled="mutationPending || isSubmitting || !hasAcceptanceOrAccreditationLetter"
            :title="!hasAcceptanceOrAccreditationLetter ? 'Requiere Carta de Aceptación para ser aprobado' : 'Dictaminar Aprobado'"
            @click="emit('approve')"
          >
            Dictaminar Aprobado
          </button>
        </template>

        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="emit('close')"
        >
          Cerrar
        </button>
      </div>
    </div>
  </div>
</template>
