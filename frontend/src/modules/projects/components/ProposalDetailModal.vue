<script setup lang="ts">
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import {
  DRAFT_STATUSES,
  PRINTABLE_STATUSES,
  isAccreditationType,
  isRejectedStatus,
  type ProposalItem,
} from '../composables/useProjectProposals'

defineProps<{
  isOpen: boolean
  project: ProposalItem | null
  accreditationDoc: Record<string, any> | null
  cartaAceptacionDoc: Record<string, any> | null
  isStaff: boolean
  isAdmin: boolean
  isReadOnly: boolean
  isCareerHead: boolean
  isCoordinator: boolean
  isVinculacion: boolean
  canSeeAudit: boolean
  canCancel: boolean
  mutationPending: boolean
  formatTecNMDate: (dateStr?: string | null) => string
}>()

const emit = defineEmits<{
  close: []
  edit: [project: ProposalItem]
  submit: [project: ProposalItem]
  audit: [project: ProposalItem]
  downloadPdf: [project: ProposalItem]
  cancel: [project: ProposalItem]
  openChangeStatus: [project: ProposalItem]
  reactivate: [project: ProposalItem]
  delete: [project: ProposalItem]
  downloadDoc: [doc: Record<string, any>, defaultFileName: string]
  downloadAccreditationDoc: []
}>()
</script>

<template>
  <div
    v-if="isOpen && project"
    id="proposalDetailModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal-card modal-card-wide">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">Detalle del Anteproyecto</h3>
        <button
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <div>
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: var(--tecnm-spacing-md);">
          <div>
            <h4 class="tecnm-field-label" style="margin-bottom: 0.25rem;">
              {{ isAccreditationType(project) ? 'Nombre de la Solución (Evento)' : 'Título del Proyecto' }}
            </h4>
            <p class="tecnm-field-value tecnm-field-value-emphasis" style="margin-bottom: 0; display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
              <span>{{ project.title }}</span>
              <span
                v-if="isAccreditationType(project)"
                class="tecnm-badge"
                style="font-size: 0.72rem; background-color: var(--tecnm-gold-accent); color: var(--color-white); font-weight: 600;"
              >
                InnovaTecNM Nacional
              </span>
            </p>
          </div>
          <div>
            <TecnmBadge :status="project.status" />
          </div>
        </div>

        <!-- Stepper de Progreso del Trámite -->
        <div class="proposal-stepper">
          <div
            class="step-item"
            :class="{
              active: ['draft', 'borrador'].includes((project.status || '').toLowerCase()),
              completed: !['draft', 'borrador'].includes((project.status || '').toLowerCase())
            }"
          >
            <div class="step-circle">1</div>
            <div class="step-label">Borrador</div>
          </div>
          <div
            class="step-line"
            :class="{ completed: !['draft', 'borrador'].includes((project.status || '').toLowerCase()) }"
          ></div>
          <div
            class="step-item"
            :class="{
              active: ['pending', 'pendiente', 'proposed', 'under_review', 'in_review'].includes((project.status || '').toLowerCase()),
              warning: ['rejected', 'rechazado'].includes((project.status || '').toLowerCase()),
              completed: ['approved', 'aprobado', 'in_progress', 'inprogress', 'completed', 'completado'].includes((project.status || '').toLowerCase())
            }"
          >
            <div class="step-circle">2</div>
            <div class="step-label">
              {{ ['rejected', 'rechazado'].includes((project.status || '').toLowerCase()) ? 'Correcciones' : 'En Revisión' }}
            </div>
          </div>
          <div
            class="step-line"
            :class="{ completed: ['approved', 'aprobado', 'in_progress', 'inprogress', 'completed', 'completado'].includes((project.status || '').toLowerCase()) }"
          ></div>
          <div
            class="step-item"
            :class="{
              active: ['approved', 'aprobado'].includes((project.status || '').toLowerCase()),
              completed: ['in_progress', 'inprogress', 'completed', 'completado'].includes((project.status || '').toLowerCase())
            }"
          >
            <div class="step-circle">3</div>
            <div class="step-label">Dictamen Aprobado</div>
          </div>
          <div
            class="step-line"
            :class="{ completed: ['in_progress', 'inprogress', 'completed', 'completado'].includes((project.status || '').toLowerCase()) }"
          ></div>
          <div
            class="step-item"
            :class="{
              active: ['in_progress', 'inprogress'].includes((project.status || '').toLowerCase()),
              completed: ['completed', 'completado'].includes((project.status || '').toLowerCase())
            }"
          >
            <div class="step-circle">4</div>
            <div class="step-label">En Residencia</div>
          </div>
        </div>

        <template v-if="isAccreditationType(project)">
          <div class="tecnm-alert tecnm-alert-info" style="margin-bottom: 1rem;">
            <strong>Modalidad de Acreditación (InnovaTecNM Nacional):</strong>
            El estudiante tramitó su acreditación mediante certamen nacional. La institución vinculada es el <strong>{{ project.companyName || 'INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA' }}</strong>. Al ser validado por la Jefatura, funge como anteproyecto aprobado para inicio de residencia activa.
          </div>

          <div class="tecnm-card" style="margin-bottom: 1.25rem; border: 1px solid var(--tecnm-border-color);">
            <div class="tecnm-card-header" style="background: var(--color-bg-light); padding: 0.75rem 1rem;">
              <h4 class="tecnm-card-title" style="font-size: 0.95rem; margin: 0;">
                Constancia Oficial de Acreditación
              </h4>
            </div>
            <div class="tecnm-card-body" style="padding: 1rem;">
              <div v-if="accreditationDoc" class="tecnm-d-flex tecnm-justify-between tecnm-align-center" style="gap: 1rem; flex-wrap: wrap;">
                <div>
                  <div style="font-weight: 600; color: var(--tecnm-blue-primary);">
                    {{ accreditationDoc.fileName }}
                  </div>
                  <div class="tecnm-text-sub" style="font-size: 0.8rem;">
                    Subido: {{ formatTecNMDate(accreditationDoc.uploadedAt) }} &bull; Estado: <TecnmBadge :status="accreditationDoc.status" />
                  </div>
                </div>
                <button
                  type="button"
                  class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
                  @click="emit('downloadAccreditationDoc')"
                >
                  Descargar / Ver Constancia &rarr;
                </button>
              </div>
              <div v-else class="tecnm-text-muted" style="font-size: 0.875rem;">
                No se encontró archivo de constancia cargado en el expediente.
              </div>
            </div>
          </div>

          <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 1rem; margin-bottom: var(--tecnm-spacing-md);">
            <div>
              <h4 class="tecnm-field-label">Institución Receptora</h4>
              <p class="tecnm-field-value">{{ project.companyName || 'INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA' }}</p>
            </div>
            <div>
              <h4 class="tecnm-field-label">Modalidad de Acreditación</h4>
              <p class="tecnm-field-value">InnovaTecNM Nacional</p>
            </div>
            <div>
              <h4 class="tecnm-field-label">Fecha de Registro</h4>
              <p class="tecnm-field-value">{{ formatTecNMDate(project.createdAt) }}</p>
            </div>
          </div>
        </template>

        <template v-else>
          <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 1rem; margin-bottom: var(--tecnm-spacing-md);">
            <div>
              <h4 class="tecnm-field-label">Empresa Receptora</h4>
              <p class="tecnm-field-value">{{ project.companyName || '—' }}</p>
            </div>
            <div>
              <h4 class="tecnm-field-label">Asesor Interno Asignado</h4>
              <p class="tecnm-field-value">{{ project.advisorName || '—' }}</p>
            </div>
            <div>
              <h4 class="tecnm-field-label">Tipo de Proyecto</h4>
              <p class="tecnm-field-value">{{ project.projectType || 'Desarrollo Tecnológico' }}</p>
            </div>
            <div>
              <h4 class="tecnm-field-label">Fecha de Registro</h4>
              <p class="tecnm-field-value">{{ formatTecNMDate(project.createdAt) }}</p>
            </div>
          </div>

          <h4 class="tecnm-field-label">Planteamiento del Problema</h4>
          <p class="tecnm-field-value tecnm-field-value-box">{{ project.problemStatement || '—' }}</p>

          <h4 class="tecnm-field-label">Justificación</h4>
          <p class="tecnm-field-value tecnm-field-value-box">{{ project.justification || '—' }}</p>

          <h4 class="tecnm-field-label">Objetivo General</h4>
          <p class="tecnm-field-value tecnm-field-value-emphasis">{{ project.generalObjective || '—' }}</p>

          <h4 class="tecnm-field-label">Objetivos Específicos</h4>
          <ul class="tecnm-field-list">
            <li v-if="!project.objectives || project.objectives.length === 0">
              No se registraron objetivos específicos.
            </li>
            <li v-for="(obj, idx) in project.objectives || []" :key="idx">
              {{ typeof obj === 'string' ? obj : obj.description }}
            </li>
          </ul>

          <div class="tecnm-card" style="margin-top: 1rem; margin-bottom: 0.5rem; border: 1px solid var(--tecnm-border-color);">
            <div class="tecnm-card-header" style="background: var(--color-bg-light); padding: 0.75rem 1rem;">
              <h4 class="tecnm-card-title" style="font-size: 0.95rem; margin: 0;">
                {{ !cartaAceptacionDoc && accreditationDoc ? 'Diploma / Constancia de InnovaTecNM' : 'Carta de Aceptación / Aprobación de la Empresa Receptora' }}
              </h4>
            </div>
            <div class="tecnm-card-body" style="padding: 1rem;">
              <div v-if="!cartaAceptacionDoc && accreditationDoc" class="tecnm-d-flex tecnm-justify-between tecnm-align-center" style="gap: 1rem; flex-wrap: wrap;">
                <div>
                  <div style="font-weight: 600; color: var(--tecnm-blue-primary);">
                    {{ accreditationDoc.fileName }}
                  </div>
                  <div class="tecnm-text-sub" style="font-size: 0.8rem;">
                    Subido: {{ formatTecNMDate(accreditationDoc.uploadedAt) }} &bull; Estado: <TecnmBadge :status="accreditationDoc.status" />
                  </div>
                </div>
                <button
                  type="button"
                  class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
                  @click="emit('downloadDoc', accreditationDoc, 'Diploma_InnovaTec.pdf')"
                >
                  Descargar / Ver Diploma &rarr;
                </button>
              </div>
              <div v-else class="tecnm-d-flex tecnm-justify-between tecnm-align-center" style="gap: 1rem; flex-wrap: wrap;">
                <div>
                  <div style="font-weight: 600; color: var(--tecnm-blue-primary);">
                    Carta de Aceptación Oficial
                  </div>
                  <div v-if="cartaAceptacionDoc" class="tecnm-text-sub" style="font-size: 0.8rem;">
                    {{ cartaAceptacionDoc.fileName }} &bull; Subido: {{ formatTecNMDate(cartaAceptacionDoc.uploadedAt) }} &bull; <TecnmBadge :status="cartaAceptacionDoc.status" />
                  </div>
                  <div v-else class="tecnm-text-muted" style="font-size: 0.8rem;">
                    No se ha adjuntado la carta de aceptación expedida por la empresa receptora.
                  </div>
                </div>
                <div v-if="cartaAceptacionDoc" style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                  <button
                    type="button"
                    class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
                    @click="emit('downloadDoc', cartaAceptacionDoc, 'Carta_Aceptacion.pdf')"
                  >
                    Descargar / Ver Carta &rarr;
                  </button>
                  <router-link
                    v-if="isRejectedStatus(project.status) || cartaAceptacionDoc.status !== 'approved'"
                    :to="{ path: '/documents', query: { projectId: project.id, documentType: 'carta_aceptacion', action: 'upload' } }"
                    class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                    title="Subir corrección de Carta de Aceptación"
                  >
                    ↻ Re-subir Carta
                  </router-link>
                </div>
                <router-link
                  v-else
                  :to="{ path: '/documents', query: { projectId: project.id } }"
                  class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                >
                  + Subir en Expediente
                </router-link>
              </div>
            </div>
          </div>
        </template>

        <div v-if="project.reviewComments" style="margin-top: var(--tecnm-spacing-md);">
          <div
            class="tecnm-alert"
            :class="['rejected', 'rechazado'].includes((project.status || '').toLowerCase()) ? 'tecnm-alert-warning' : 'tecnm-alert-info'"
            style="margin-bottom: 0;"
          >
            <h4 class="tecnm-field-label" style="margin-top: 0; color: inherit;">
              {{ ['rejected', 'rechazado'].includes((project.status || '').toLowerCase()) ? 'Observaciones y Correcciones Requeridas por la División / Revisor:' : 'Observaciones Registradas en el Dictamen:' }}
            </h4>
            <p style="margin: 0.25rem 0 0 0; white-space: pre-wrap;">{{ project.reviewComments }}</p>
            <div v-if="['rejected', 'rechazado'].includes((project.status || '').toLowerCase()) && !isReadOnly" style="margin-top: 0.75rem; display: flex; gap: 0.5rem; flex-wrap: wrap;">
              <button
                type="button"
                class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                style="display: inline-flex; align-items: center; gap: 0.35rem;"
                @click="emit('close'); emit('edit', project)"
              >
                <svg xmlns="http://www.w3.org/2000/svg" width="14" height="14" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                  <path stroke-linecap="round" stroke-linejoin="round" d="m16.862 4.487 1.687-1.688a1.875 1.875 0 1 1 2.652 2.652L10.582 16.07a4.5 4.5 0 0 1-1.897 1.13L6 18l.8-2.685a4.5 4.5 0 0 1 1.13-1.897l8.932-8.931Zm0 0L19.5 7.125M18 14v4.75A2.25 2.25 0 0 1 15.75 21H5.25A2.25 2.25 0 0 1 3 18.75V8.25A2.25 2.25 0 0 1 5.25 6H10" />
                </svg>
                Realizar Correcciones
              </button>
              <button
                type="button"
                class="tecnm-btn tecnm-btn-warning tecnm-btn-sm"
                style="display: inline-flex; align-items: center; gap: 0.35rem; font-weight: 600;"
                :disabled="mutationPending"
                @click="emit('submit', project); emit('close')"
              >
                <svg xmlns="http://www.w3.org/2000/svg" width="14" height="14" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                  <path stroke-linecap="round" stroke-linejoin="round" d="m4.5 12.75 6 6 9-13.5" />
                </svg>
                Ya atendí las observaciones
              </button>
            </div>
          </div>
        </div>
      </div>

      <div class="tecnm-modal-footer tecnm-d-flex tecnm-justify-between tecnm-align-center tecnm-flex-wrap tecnm-gap-2">
        <div class="tecnm-d-flex tecnm-align-center tecnm-flex-wrap tecnm-gap-2">
          <button
            v-if="!isReadOnly && !isVinculacion && (isStaff ? !['completed', 'cancelled', 'cancelado'].includes((project.status || '').toLowerCase()) : (DRAFT_STATUSES.includes((project.status || '').toLowerCase()) && !isAccreditationType(project)))"
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            @click="emit('close'); emit('edit', project)"
          >
            {{ isStaff ? 'Editar Anteproyecto' : 'Editar Borrador' }}
          </button>

          <button
            v-if="!isReadOnly && !isVinculacion && ['draft', 'borrador', 'rejected', 'rechazado'].includes((project.status || '').toLowerCase()) && !isAccreditationType(project)"
            type="button"
            :class="isRejectedStatus(project.status) ? 'tecnm-btn tecnm-btn-warning' : 'tecnm-btn tecnm-btn-primary'"
            :disabled="mutationPending"
            @click="emit('submit', project); emit('close')"
          >
            {{ isRejectedStatus(project.status) ? 'Ya atendí las observaciones' : 'Enviar a Revisión' }}
          </button>

          <router-link
            v-if="isStaff && ['pending', 'pendiente', 'proposed', 'under_review'].includes((project.status || '').toLowerCase())"
            to="/projects/review"
            class="tecnm-btn tecnm-btn-primary"
            @click="emit('close')"
          >
            Ir a Dictamen
          </router-link>

          <button
            v-if="canSeeAudit"
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            @click="emit('audit', project)"
          >
            Auditoría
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
            v-if="canCancel"
            type="button"
            class="tecnm-btn tecnm-btn-danger"
            :disabled="mutationPending"
            @click="emit('cancel', project)"
          >
            Cancelar Solicitud
          </button>

          <button
            v-if="!isReadOnly && !isVinculacion && (isAdmin || isCareerHead || isCoordinator) && ['approved', 'aprobado', 'in_progress', 'inprogress', 'en_progreso', 'completed', 'completado', 'rejected', 'rechazado', 'draft', 'borrador'].includes((project.status || '').toLowerCase())"
            type="button"
            class="tecnm-btn tecnm-btn-warning"
            @click="emit('openChangeStatus', project)"
          >
            Regresar a Revisión / Observación
          </button>

          <button
            v-if="isAdmin && (!project.isActive || ['cancelled', 'cancelado'].includes((project.status || '').toLowerCase()))"
            type="button"
            class="tecnm-btn tecnm-btn-success"
            :disabled="mutationPending"
            @click="emit('reactivate', project)"
          >
            Reactivar
          </button>

          <button
            v-if="isAdmin"
            type="button"
            class="tecnm-btn tecnm-btn-danger"
            :disabled="mutationPending"
            @click="emit('delete', project)"
          >
            Eliminar
          </button>
        </div>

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

<style scoped>
.proposal-stepper {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin: 1.25rem 0 1.75rem 0;
  padding: 1rem 1.25rem;
  background: var(--color-bg-light);
  border-radius: 8px;
  border: 1px solid var(--color-border);
}

.step-item {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.35rem;
  z-index: 1;
}

.step-circle {
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: var(--color-border-medium);
  color: var(--color-white);
  font-weight: 700;
  font-size: 0.85rem;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s ease;
}

.step-label {
  font-size: 0.78rem;
  color: var(--color-text-secondary);
  font-weight: 600;
  text-align: center;
}

.step-item.active .step-circle {
  background: var(--color-primary);
  box-shadow: 0 0 0 3px rgba(27, 57, 106, 0.2);
}

.step-item.active .step-label {
  color: var(--color-primary-text);
  font-weight: 700;
}

.step-item.completed .step-circle {
  background: var(--tecnm-success);
}

.step-item.completed .step-label {
  color: var(--tecnm-success);
}

.step-item.warning .step-circle {
  background: var(--tecnm-warning);
  box-shadow: 0 0 0 3px rgba(217, 119, 6, 0.2);
}

.step-item.warning .step-label {
  color: var(--tecnm-warning);
  font-weight: 700;
}

.step-line {
  flex: 1;
  height: 3px;
  background: var(--color-border-medium);
  margin: 0 0.5rem;
  margin-bottom: 1.25rem;
}

.step-line.completed {
  background: var(--tecnm-success);
}
</style>
