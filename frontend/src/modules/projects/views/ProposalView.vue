<script setup lang="ts">
import { UiBasePage, UiTable } from '@/shared/components'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import TecnmAdvisorFilter from '@/shared/components/TecnmAdvisorFilter.vue'
import ProposalFormModal from '../components/ProposalFormModal.vue'
import ProposalDetailModal from '../components/ProposalDetailModal.vue'
import ProposalStatusModal from '../components/ProposalStatusModal.vue'
import {
  DRAFT_STATUSES,
  PRINTABLE_STATUSES,
  isAccreditationType,
  isRejectedStatus,
  useProjectProposals,
} from '../composables/useProjectProposals'

const {
  authStore,
  mutationPending,
  proposals,
  searchTerm,
  statusFilter,
  includeInactive,
  includeCancelled,
  isLoading,
  isSubmitting,
  selectedCareerFilter,
  selectedAdvisorFilter,
  careersList,
  advisorsList,
  pageNumber,
  pageSize,
  totalCount,
  totalPages,
  alertMessage,
  alertType,
  isModalOpen,
  isEditMode,
  formError,
  isDetailOpen,
  selectedProject,
  accreditationDoc,
  cartaAceptacionDoc,
  initialStudent,
  initialCompany,
  form,
  isStaff,
  canCancelProposal,
  assignedAdvisorName,
  hasAdvisor,
  latestAccreditationProject,
  isAccreditationUnderReview,
  isAccreditationReturned,
  isAccreditationCompleted,
  isAccreditationDenied,
  canCreateProposal,
  loadStudentProposals,
  addObjective,
  removeObjective,
  openCreateModal,
  openEditModal,
  openDetailModal,
  downloadDoc,
  downloadAccreditationDoc,
  handleProposalSubmit,
  submitProposal,
  cancelProposal,
  reactivateProposal,
  isChangeStatusModalOpen,
  projectToChangeStatus,
  changeStatusTarget,
  changeStatusComments,
  isChangingStatus,
  openChangeStatusDialog,
  handleConfirmChangeStatus,
  deleteProposal,
  downloadProposalPdf,
  handleOpenSearch,
  handleAudit,
  formatTecNMDate,
} = useProjectProposals()
</script>

<template>
  <UiBasePage>
    <div
      v-if="alertMessage"
      id="alertContainer"
      class="tecnm-alert"
      :class="`tecnm-alert-${alertType}`"
      role="alert"
    >
      <span>{{ alertMessage }}</span>
    </div>

    <div
      v-if="authStore.hasRole('student') && !isStaff && !hasAdvisor"
      class="tecnm-alert tecnm-alert-info"
      role="alert"
      style="margin-bottom: 1rem;"
    >
      <span><strong>Asignación de Asesor:</strong> Aún no cuentas con un Asesor Académico asignado. Tu Jefatura de División Académica designará a tu asesor según la temática de tu anteproyecto durante el proceso de revisión.</span>
    </div>

    <div class="tecnm-actions-bar">
      <div>
        <h1 class="tecnm-page-title">Solicitud de Anteproyecto de Residencia</h1>
        <p class="tecnm-page-subtitle">Registro y seguimiento de propuestas de residencia profesional</p>
      </div>
      <div class="tecnm-page-actions">
        <button
          v-if="isStaff"
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="handleOpenSearch"
        >
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
            <path stroke-linecap="round" stroke-linejoin="round" d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z" />
          </svg>
          <span>Abrir búsqueda</span>
        </button>
        <span v-if="isStaff" class="tecnm-page-actions-divider" aria-hidden="true"></span>
        <button
          v-if="canCreateProposal"
          id="openProposalModalBtn"
          type="button"
          class="tecnm-btn tecnm-btn-primary"
          @click="openCreateModal"
        >
          + Registrar Nuevo Anteproyecto
        </button>
      </div>
    </div>

    <template v-if="!isStaff && latestAccreditationProject">
      <div v-if="isAccreditationUnderReview" class="tecnm-alert tecnm-alert-info" role="alert" style="margin-bottom: 1rem;">
        <div>
          <strong>Trámite de InnovaTecNM Nacional en Revisión por la Jefatura:</strong>
          <p class="tecnm-mt-1 tecnm-mb-0">
            Has enviado tu constancia oficial de <strong>InnovaTecNM Nacional</strong>. El registro de nuevo anteproyecto ordinario se encuentra pausado mientras se realiza el dictamen. Al ser aprobada, tu anteproyecto quedará validado y se te asignará asesor institucional.
          </p>
        </div>
      </div>

      <div v-else-if="isAccreditationReturned" class="tecnm-alert tecnm-alert-warning" role="alert" style="margin-bottom: 1rem;">
        <div class="tecnm-d-flex tecnm-justify-between tecnm-align-center tecnm-flex-wrap tecnm-gap-2">
          <div>
            <strong>Constancia de InnovaTecNM Nacional con Observaciones:</strong>
            <p class="tecnm-mt-1 tecnm-mb-0">{{ latestAccreditationProject.reviewComments }}</p>
          </div>
          <router-link to="/dashboard" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm">
            Ir al Panel para Corregir &rarr;
          </router-link>
        </div>
      </div>

      <div v-else-if="isAccreditationCompleted" class="tecnm-alert tecnm-alert-success" role="alert" style="margin-bottom: 1rem;">
        <div>
          <strong>¡Anteproyecto Validado mediante InnovaTecNM Nacional!</strong>
          <p class="tecnm-mt-1 tecnm-mb-0">
            Tu constancia fue aprobada satisfactoriamente. Tu anteproyecto se encuentra validado y tu residencia continúa activa con tu asesor académico para la entrega y evaluación de tus formatos ordinarios.
          </p>
        </div>
      </div>

      <div v-else-if="isAccreditationDenied" class="tecnm-alert tecnm-alert-danger" role="alert" style="margin-bottom: 1rem;">
        <div>
          <strong>Acreditación por InnovaTecNM No Aprobada:</strong>
          <p class="tecnm-mt-1 tecnm-mb-0">
            Tu solicitud de acreditación no fue aprobada por la Jefatura de Carrera.
            <span v-if="latestAccreditationProject.reviewComments"> Motivo: <em>{{ latestAccreditationProject.reviewComments }}</em>.</span>
            Se han reactivado las opciones para que puedas registrar tu anteproyecto ordinario o volver a tramitar la constancia desde el panel principal.
          </p>
        </div>
      </div>
    </template>

    <div class="tecnm-card">
      <div class="tecnm-card-header">
        <h3 class="tecnm-card-title">{{ isStaff ? 'Historial de Anteproyectos Registrados' : 'Mis Anteproyectos Registrados' }}</h3>
      </div>
      <div class="tecnm-card-toolbar">
        <div class="tecnm-form-group tecnm-mb-0 tecnm-search-box" style="margin-bottom: 0; min-width: 240px;">
          <input
            id="proposalSearchInput"
            v-model="searchTerm"
            type="search"
            class="tecnm-form-control"
            placeholder="Buscar por título, estudiante, empresa..."
            @input="pageNumber = 1; loadStudentProposals()"
          />
        </div>

        <div class="tecnm-form-group tecnm-mb-0 tecnm-filter-group" style="margin-bottom: 0;">
          <label for="proposalStatusFilter" class="tecnm-label tecnm-sr-only">Filtrar por Estatus</label>
          <select
            id="proposalStatusFilter"
            v-model="statusFilter"
            class="tecnm-form-control"
            @change="pageNumber = 1; loadStudentProposals()"
          >
            <option value="all">Todos los Estatus</option>
            <option value="draft">Borradores</option>
            <option value="pending">En Revisión / Pendientes</option>
            <option value="approved">Aprobados</option>
            <option value="in_progress">En Residencia / En Curso</option>
            <option value="rejected">Devueltos con Observaciones</option>
            <option value="completed">Concluidos</option>
            <option value="cancelled">Cancelados</option>
          </select>
        </div>

        <div v-if="isStaff && !authStore.isCareerHead" class="tecnm-d-flex tecnm-align-center tecnm-gap-2" style="display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
          <label for="proposalCareerFilter" class="tecnm-field-label" style="margin-bottom: 0; white-space: nowrap; font-size: 0.85rem;">Carrera:</label>
          <select
            id="proposalCareerFilter"
            v-model="selectedCareerFilter"
            class="tecnm-form-control"
            style="min-width: 180px; font-size: 0.85rem;"
            @change="pageNumber = 1; loadStudentProposals()"
          >
            <option value="all">{{ authStore.isCoordinator ? 'Mis Carreras Asignadas' : 'Todas las Carreras' }}</option>
            <option v-for="c in careersList" :key="c.id" :value="String(c.id)">
              {{ c.name }}
            </option>
          </select>
        </div>

        <TecnmAdvisorFilter
          v-if="isStaff"
          v-model="selectedAdvisorFilter"
          :advisors="advisorsList"
          empty-value="all"
          @change="pageNumber = 1; loadStudentProposals()"
        />

        <div class="tecnm-toolbar-actions">
          <label v-if="!authStore.isCareerHead" class="tecnm-switch-label">
            <span class="tecnm-switch">
              <input
                id="proposalIncludeInactiveToggle"
                v-model="includeInactive"
                type="checkbox"
                @change="pageNumber = 1; loadStudentProposals()"
              />
              <span class="tecnm-switch-slider"></span>
            </span>
            Mostrar inactivos
          </label>

          <label class="tecnm-switch-label">
            <span class="tecnm-switch">
              <input
                id="proposalIncludeCancelledToggle"
                v-model="includeCancelled"
                type="checkbox"
                @change="pageNumber = 1; loadStudentProposals()"
              />
              <span class="tecnm-switch-slider"></span>
            </span>
            Mostrar cancelados
          </label>

          <button
            id="refreshProposalsBtn"
            type="button"
            class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
            @click="loadStudentProposals"
          >
            Recargar Historial
          </button>
        </div>
      </div>

      <div class="tecnm-card-body">
        <UiTable label="Anteproyectos" class="tecnm-table-responsive">
          <table class="tecnm-table tecnm-table-striped">
            <thead>
              <tr>
                <th>Título del Proyecto</th>
                <th v-if="isStaff">Estudiante</th>
                <th>Empresa Receptora</th>
                <th>Tipo</th>
                <th>Fecha Registro</th>
                <th>Estado</th>
                <th>Acciones</th>
              </tr>
            </thead>
            <tbody id="studentProposalsTableBody">
              <tr v-if="isLoading">
                <td :colspan="isStaff ? 7 : 6" class="tecnm-table-empty">
                  Cargando solicitudes de anteproyecto...
                </td>
              </tr>
              <tr v-else-if="proposals.length === 0">
                <td :colspan="isStaff ? 7 : 6" class="tecnm-table-empty">
                  No hay solicitudes de anteproyecto registradas.
                </td>
              </tr>
              <tr
                v-for="p in proposals"
                v-else
                :key="p.id"
              >
                <td>
                  <div style="display: inline-flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
                    <strong>{{ p.title }}</strong>
                    <span
                      v-if="isAccreditationType(p)"
                      class="tecnm-badge"
                      style="font-size: 0.72rem; background-color: var(--tecnm-gold-accent); color: var(--color-white); font-weight: 600;"
                    >
                      InnovaTecNM Nacional
                    </span>
                  </div>
                  <div
                    v-if="['rejected', 'rechazado'].includes((p.status || '').toLowerCase()) && p.reviewComments"
                    class="tecnm-text-muted"
                    style="font-size: 0.78rem; color: var(--tecnm-warning); margin-top: 0.25rem; display: flex; align-items: center; gap: 0.25rem;"
                  >
                    <svg xmlns="http://www.w3.org/2000/svg" width="14" height="14" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                      <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m9-.75a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9 3.75h.008v.008H12v-.008Z" />
                    </svg>
                    <span>Observaciones: {{ p.reviewComments.length > 80 ? p.reviewComments.substring(0, 80) + '...' : p.reviewComments }}</span>
                  </div>
                </td>
                <td v-if="isStaff">{{ p.studentName || '—' }}</td>
                <td>{{ p.companyName || '—' }}</td>
                <td>{{ isAccreditationType(p) ? 'InnovaTecNM Nacional' : (p.projectType || 'Desarrollo') }}</td>
                <td>{{ formatTecNMDate(p.createdAt) }}</td>
                <td>
                  <TecnmBadge :status="p.status" />
                </td>
                <td>
                  <div class="tecnm-row-actions">
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="openDetailModal(p)"
                    >
                      Ver detalle
                    </button>
                    <button
                      v-if="!authStore.isReadOnly && !authStore.hasRole('vinculacion') && (isStaff ? !['completed', 'cancelled'].includes((p.status || '').toLowerCase()) : (DRAFT_STATUSES.includes((p.status || '').toLowerCase()) && !isAccreditationType(p)))"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="openEditModal(p)"
                    >
                      {{ isStaff ? 'Editar' : 'Editar borrador' }}
                    </button>
                    <button
                      v-if="!authStore.isReadOnly && !authStore.hasRole('vinculacion') && ['draft', 'borrador', 'rejected', 'rechazado'].includes((p.status || '').toLowerCase()) && !isAccreditationType(p)"
                      type="button"
                      :class="isRejectedStatus(p.status) ? 'tecnm-btn tecnm-btn-warning tecnm-btn-sm' : 'tecnm-btn tecnm-btn-primary tecnm-btn-sm'"
                      :disabled="mutationPending"
                      @click="submitProposal(p)"
                    >
                      {{ isRejectedStatus(p.status) ? 'Ya atendí las observaciones' : 'Enviar a revisión' }}
                    </button>
                    <button
                      v-if="PRINTABLE_STATUSES.includes((p.status || '').toLowerCase())"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="downloadProposalPdf(p)"
                    >
                      Descargar PDF
                    </button>
                    <button
                      v-if="authStore.canSeeAudit"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="handleAudit(p)"
                    >
                      Auditoría
                    </button>
                    <button
                      v-if="canCancelProposal(p)"
                      type="button"
                      class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                      :disabled="mutationPending"
                      @click="cancelProposal(p)"
                    >
                      Cancelar solicitud
                    </button>
                    <button
                      v-if="authStore.isAdmin && (!p.isActive || ['cancelled', 'cancelado'].includes((p.status || '').toLowerCase()))"
                      type="button"
                      class="tecnm-btn tecnm-btn-success tecnm-btn-sm"
                      :disabled="mutationPending"
                      @click="reactivateProposal(p)"
                    >
                      Reactivar
                    </button>
                    <button
                      v-if="!authStore.isReadOnly && !authStore.hasRole('vinculacion') && (authStore.isAdmin || authStore.isCareerHead || authStore.isCoordinator) && ['approved', 'aprobado', 'in_progress', 'inprogress', 'en_progreso', 'completed', 'completado', 'rejected', 'rechazado', 'draft', 'borrador'].includes((p.status || '').toLowerCase())"
                      type="button"
                      class="tecnm-btn tecnm-btn-warning tecnm-btn-sm"
                      title="Regresar a revisión o solicitar observaciones"
                      @click="openChangeStatusDialog(p)"
                    >
                      Regresar a Revisión / Observación
                    </button>
                    <button
                      v-if="authStore.isAdmin"
                      type="button"
                      class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                      :disabled="mutationPending"
                      @click="deleteProposal(p)"
                    >
                      Eliminar
                    </button>
                  </div>
                </td>
              </tr>
            </tbody>
          </table>
        </UiTable>

        <TecnmPagination
          v-if="totalCount > 0"
          :current-page="pageNumber"
          :total-pages="totalPages"
          :total-count="totalCount"
          :page-size="pageSize"
          @update:current-page="pageNumber = $event"
          @page-change="loadStudentProposals"
        />
      </div>
    </div>

    <ProposalFormModal
      :is-open="isModalOpen"
      :is-edit-mode="isEditMode"
      :is-staff="isStaff"
      :is-student-role="authStore.hasRole('student')"
      :form="form"
      :form-error="formError"
      :is-submitting="isSubmitting"
      :mutation-pending="mutationPending"
      :initial-student="initialStudent"
      :initial-company="initialCompany"
      :assigned-advisor-name="assignedAdvisorName"
      @close="isModalOpen = false"
      @submit="handleProposalSubmit"
      @add-objective="addObjective"
      @remove-objective="removeObjective"
    />

    <ProposalDetailModal
      :is-open="isDetailOpen"
      :project="selectedProject"
      :accreditation-doc="accreditationDoc"
      :carta-aceptacion-doc="cartaAceptacionDoc"
      :is-staff="isStaff"
      :is-admin="authStore.isAdmin"
      :is-read-only="authStore.isReadOnly"
      :is-career-head="authStore.isCareerHead"
      :is-coordinator="authStore.isCoordinator"
      :is-vinculacion="authStore.hasRole('vinculacion')"
      :can-see-audit="authStore.canSeeAudit"
      :can-cancel="canCancelProposal(selectedProject)"
      :mutation-pending="mutationPending"
      :format-tec-n-m-date="formatTecNMDate"
      @close="isDetailOpen = false"
      @edit="openEditModal"
      @submit="submitProposal"
      @audit="handleAudit"
      @download-pdf="downloadProposalPdf"
      @cancel="cancelProposal"
      @open-change-status="openChangeStatusDialog"
      @reactivate="reactivateProposal"
      @delete="deleteProposal"
      @download-doc="downloadDoc"
      @download-accreditation-doc="downloadAccreditationDoc"
    />

    <ProposalStatusModal
      :is-open="isChangeStatusModalOpen"
      :project="projectToChangeStatus"
      :target-status="changeStatusTarget"
      :comments="changeStatusComments"
      :is-changing="isChangingStatus"
      :mutation-pending="mutationPending"
      @close="isChangeStatusModalOpen = false"
      @update:target-status="val => changeStatusTarget = val"
      @update:comments="val => changeStatusComments = val"
      @confirm="handleConfirmChangeStatus"
    />
  </UiBasePage>
</template>

<style scoped>
.tecnm-row-actions {
  display: inline-flex;
  gap: 0.35rem;
}
</style>
