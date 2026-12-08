<script setup lang="ts">
import { ref } from 'vue'
import { UiBasePage, UiTable } from '@/shared/components'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import TecnmAdvisorFilter from '@/shared/components/TecnmAdvisorFilter.vue'
import TecnmTableToolbar from '@/shared/components/TecnmTableToolbar.vue'
import TecnmExportButton from '@/shared/components/TecnmExportButton.vue'
import ProjectReviewModal from '../components/ProjectReviewModal.vue'
import ProjectUnapproveModal from '../components/ProjectUnapproveModal.vue'
import DocumentPreviewModal from '../components/DocumentPreviewModal.vue'
import { PRINTABLE_STATUSES, useProjectReview } from '../composables/useProjectReview'

const isExportingPdf = ref(false)

const {
  authStore,
  mutationPending,
  sortedProjects,
  totalCount,
  totalPages,
  pageNumber,
  pageSize,
  toggleSort,
  getSortIcon,
  isSortActive,
  includeInactive,
  includeCancelled,
  isLoading,
  alertMessage,
  alertType,
  formatTecNMDate,
  isDictaminable,
  isAccreditation,
  getAccreditationBadgeLabel,
  getActionLabel,
  isReviewModalOpen,
  selectedProject,
  reviewComments,
  selectedAdvisorId,
  initialReviewAdvisor,
  currentAdvisorLoad,
  selectedAdvisorCandidate,
  accreditationDocs,
  activeAccreditationDocId,
  cartaAceptacionDoc,
  isPreviewModalOpen,
  previewDoc,
  previewObjectUrl,
  isSubmitting,
  isCartaInlineVisible,
  inlineCartaUrl,
  inlineCartaLoading,
  inlineCartaError,
  isAccreditationInlineVisible,
  inlineAccreditationUrl,
  inlineAccreditationLoading,
  inlineAccreditationError,
  canAssignAdvisor,
  CAREERS,
  filteredCareers,
  selectedCareerFilter,
  selectedAdvisorFilter,
  advisorsList,
  searchTerm,
  isDisapproveModalOpen,
  disapproveTargetStatus,
  disapproveComments,
  isDisapproving,
  hasAcceptanceOrAccreditationLetter,
  openDisapproveDialog,
  handleConfirmDisapprove,
  onSearchSubmit,
  loadProjects,
  handleOpenSearch,
  openReviewModal,
  closeDetailModal,
  toggleInlineCarta,
  toggleInlineAccreditation,
  closePreviewModal,
  downloadDoc,
  handleValidateAccreditation,
  handleAssignAdvisor,
  handleApprove,
  handleReject,
  handleSoftDelete,
  downloadProjectPdf,
  handleAudit,
  handleExportPdf: exportPdf,
} = useProjectReview()

async function handleExportPdf() {
  isExportingPdf.value = true
  try {
    await exportPdf()
  } finally {
    isExportingPdf.value = false
  }
}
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

    <div class="tecnm-actions-bar">
      <div>
        <h1 class="tecnm-page-title">
          {{ authStore.isCareerHead ? 'Dictamen de Anteproyectos' : 'Revisión y Dictamen de Anteproyectos' }}
        </h1>
        <p class="tecnm-page-subtitle">
          {{ authStore.isCareerHead ? 'Evaluación técnica y emisión de dictamen de anteproyectos de los estudiantes de tu carrera' : 'Evaluación técnica y emisión de dictamen de anteproyectos de residencia profesional' }}
        </p>
      </div>
      <div class="tecnm-page-actions">
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="handleOpenSearch"
        >
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
            <path stroke-linecap="round" stroke-linejoin="round" d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z" />
          </svg>
          <span>Abrir búsqueda</span>
        </button>
      </div>
    </div>

    <div class="tecnm-card">
      <div class="tecnm-card-header">
        <h3 class="tecnm-card-title">Lista de Anteproyectos</h3>
      </div>

      <TecnmTableToolbar
        v-model="searchTerm"
        search-placeholder="Buscar por título, alumno, matrícula..."
        search-id="reviewSearchInput"
        @search="onSearchSubmit"
      >
        <template #filters>
          <div v-if="!authStore.isCareerHead" class="tecnm-d-flex tecnm-align-center tecnm-gap-2" style="display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
            <label for="reviewCareerFilter" class="tecnm-field-label" style="margin-bottom: 0; white-space: nowrap; font-size: 0.85rem;">Carrera:</label>
            <select
              id="reviewCareerFilter"
              v-model="selectedCareerFilter"
              class="tecnm-form-control tecnm-filter-select"
              style="min-width: 220px; font-size: 0.85rem;"
              @change="pageNumber = 1; loadProjects()"
            >
              <option value="all">{{ authStore.isCoordinator ? 'Mis Carreras Asignadas' : 'Todas las Carreras' }}</option>
              <option v-for="(name, id) in filteredCareers" :key="id" :value="id">
                {{ name }}
              </option>
            </select>
          </div>

          <div v-else class="tecnm-d-flex tecnm-align-center tecnm-gap-2" style="display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
            <label for="careerHeadReviewScope" class="tecnm-field-label" style="margin-bottom: 0; white-space: nowrap; font-size: 0.85rem;">Vista:</label>
            <select
              id="careerHeadReviewScope"
              v-model="selectedCareerFilter"
              class="tecnm-form-control tecnm-filter-select"
              style="min-width: 220px; font-size: 0.85rem;"
              @change="pageNumber = 1; loadProjects()"
            >
              <option value="all">Anteproyectos de Mi Carrera</option>
              <option value="my_advised">Anteproyectos Asesorados</option>
            </select>
          </div>

          <TecnmAdvisorFilter
            v-if="!authStore.hasRole('advisor')"
            v-model="selectedAdvisorFilter"
            :advisors="advisorsList"
            empty-value=""
            @change="pageNumber = 1; loadProjects()"
          />
        </template>

        <template #actions>
          <label v-if="!authStore.isCareerHead" class="tecnm-switch-label">
            <span class="tecnm-switch">
              <input
                id="includeInactiveToggle"
                v-model="includeInactive"
                type="checkbox"
                @change="pageNumber = 1; loadProjects()"
              />
              <span class="tecnm-switch-slider"></span>
            </span>
            Mostrar inactivos
          </label>
          <label class="tecnm-switch-label">
            <span class="tecnm-switch">
              <input
                id="includeCancelledToggle"
                v-model="includeCancelled"
                type="checkbox"
                @change="pageNumber = 1; loadProjects()"
              />
              <span class="tecnm-switch-slider"></span>
            </span>
            Mostrar cancelados
          </label>
          <TecnmExportButton
            id="exportProjectsBtn"
            formats="pdf"
            :loading="isExportingPdf"
            @export="handleExportPdf"
          />
        </template>
      </TecnmTableToolbar>

      <div class="tecnm-card-body">
        <UiTable label="Anteproyectos" class="tecnm-table-responsive">
          <table id="projectsTable" class="tecnm-table tecnm-table-striped">
            <thead>
              <tr>
                <th
                  class="tecnm-th-sortable"
                  style="width: 55px; text-align: center;"
                  @click="toggleSort('AlphabeticalIndex')"
                >
                  #
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('AlphabeticalIndex') }">
                    {{ getSortIcon('AlphabeticalIndex') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('Title')">
                  Título del Proyecto
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('Title') }">
                    {{ getSortIcon('Title') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('StudentName')">
                  Estudiante y Carrera
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('StudentName') }">
                    {{ getSortIcon('StudentName') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('AdvisorName')">
                  Asesor Asignado
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('AdvisorName') }">
                    {{ getSortIcon('AdvisorName') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('CompanyName')">
                  Empresa / Institución
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('CompanyName') }">
                    {{ getSortIcon('CompanyName') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('CreatedAt')">
                  Fecha Registro
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('CreatedAt') }">
                    {{ getSortIcon('CreatedAt') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('Status')">
                  Estado
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('Status') }">
                    {{ getSortIcon('Status') }}
                  </span>
                </th>
                <th class="tecnm-th-actions">Acciones</th>
              </tr>
            </thead>
            <tbody id="projectsTableBody">
              <tr v-if="isLoading">
                <td colspan="8" class="tecnm-table-empty">
                  Cargando anteproyectos...
                </td>
              </tr>
              <tr v-else-if="sortedProjects.length === 0">
                <td colspan="8" class="tecnm-table-empty">
                  <span v-if="includeInactive">No hay anteproyectos inactivos (deshabilitados) registrados.</span>
                  <span v-else>No hay anteproyectos que coincidan con los filtros seleccionados.</span>
                </td>
              </tr>
              <tr
                v-for="p in sortedProjects"
                v-else
                :key="p.id"
              >
                <td style="text-align: center; font-weight: 600; color: var(--color-gray-700);">
                  {{ p.alphabeticalIndex != null ? p.alphabeticalIndex : '—' }}
                </td>
                <td>
                  <strong>{{ p.title }}</strong>
                  <span
                    v-if="isAccreditation(p)"
                    class="tecnm-badge"
                    style="margin-left: 0.5rem; font-size: 0.72rem; background-color: var(--tecnm-gold-accent); color: var(--color-white);"
                  >
                    {{ getAccreditationBadgeLabel(p) }}
                  </span>
                </td>
                <td>
                  <div>{{ p.studentName || '—' }}</div>
                  <small v-if="p.careerId || p.career" style="color: var(--tecnm-blue-primary); font-size: 0.75rem;">
                    {{ (p.careerId ? CAREERS[p.careerId] : '') || p.career }}
                  </small>
                  <span
                    v-if="authStore.isCareerHead && authStore.userCareerId && p.careerId && Number(p.careerId) !== Number(authStore.userCareerId)"
                    class="tecnm-badge tecnm-badge-info"
                    style="font-size: 0.68rem; margin-left: 0.35rem; display: inline-block; vertical-align: middle;"
                    title="Estudiante de otra carrera asignado para asesoría académica"
                  >
                    Asesoría Externa
                  </span>
                </td>
                <td>
                  <div v-if="p.advisorName && p.advisorName.trim()">
                    <strong style="color: var(--tecnm-blue-primary);">{{ p.advisorName }}</strong>
                    <div>
                      <span
                        class="tecnm-badge"
                        style="font-size: 0.72rem; margin-top: 2px; background: var(--color-info-badge); color: var(--color-info-text); border: 1px solid var(--color-info-border);"
                      >
                        {{ Math.max(1, p.advisorAssignedStudentsCount || 0) }} alumno(s) asignado(s)
                      </span>
                    </div>
                  </div>
                  <span v-else class="tecnm-badge tecnm-badge-secondary" style="font-size: 0.75rem;">
                    No asignado
                  </span>
                </td>
                <td>{{ p.companyName || '—' }}</td>
                <td>{{ formatTecNMDate(p.createdAt) }}</td>
                <td>
                  <TecnmBadge :status="p.status" />
                </td>
                <td>
                  <div class="tecnm-row-actions">
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="openReviewModal(p)"
                    >
                      {{ getActionLabel(p) }}
                    </button>
                    <router-link
                      :to="{ path: '/activities/schedule', query: { projectId: p.id } }"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      title="Ver Cronograma de Actividades"
                    >
                      Cronograma
                    </router-link>
                    <button
                      v-if="PRINTABLE_STATUSES.includes((p.status || '').toLowerCase())"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      title="Descargar Anteproyecto PDF"
                      @click="downloadProjectPdf(p)"
                    >
                      PDF
                    </button>
                    <button
                      v-if="authStore.canSeeAudit"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="handleAudit(p)"
                    >
                      Auditoría
                    </button>
                  </div>
                </td>
              </tr>
            </tbody>
          </table>
        </UiTable>

        <TecnmPagination
          v-if="totalCount > 0"
          v-model:currentPage="pageNumber"
          v-model:pageSize="pageSize"
          :totalPages="totalPages"
          :totalCount="totalCount"
          @page-change="loadProjects"
        />
      </div>
    </div>

    <ProjectReviewModal
      :is-open="isReviewModalOpen"
      :project="selectedProject"
      :review-comments="reviewComments"
      :selected-advisor-id="selectedAdvisorId"
      :initial-review-advisor="initialReviewAdvisor"
      :current-advisor-load="currentAdvisorLoad"
      :selected-advisor-candidate="selectedAdvisorCandidate"
      :accreditation-docs="accreditationDocs"
      :active-accreditation-doc-id="activeAccreditationDocId"
      :carta-aceptacion-doc="cartaAceptacionDoc"
      :is-carta-inline-visible="isCartaInlineVisible"
      :inline-carta-url="inlineCartaUrl"
      :inline-carta-loading="inlineCartaLoading"
      :inline-carta-error="inlineCartaError"
      :is-accreditation-inline-visible="isAccreditationInlineVisible"
      :inline-accreditation-url="inlineAccreditationUrl"
      :inline-accreditation-loading="inlineAccreditationLoading"
      :inline-accreditation-error="inlineAccreditationError"
      :is-submitting="isSubmitting"
      :mutation-pending="mutationPending"
      :can-assign-advisor="canAssignAdvisor"
      :has-acceptance-or-accreditation-letter="hasAcceptanceOrAccreditationLetter"
      :is-admin="authStore.isAdmin"
      :is-read-only="authStore.isReadOnly"
      :is-career-head="authStore.isCareerHead"
      :is-coordinator="authStore.isCoordinator"
      :is-vinculacion="authStore.hasRole('vinculacion')"
      :is-accreditation="isAccreditation(selectedProject)"
      :accreditation-badge-label="getAccreditationBadgeLabel(selectedProject)"
      :is-dictaminable="isDictaminable(selectedProject?.status)"
      :format-tec-n-m-date="formatTecNMDate"
      @close="closeDetailModal"
      @update:review-comments="val => reviewComments = val"
      @update:selected-advisor-id="val => selectedAdvisorId = val"
      @update:selected-advisor-candidate="val => selectedAdvisorCandidate = val"
      @assign-advisor="handleAssignAdvisor"
      @toggle-inline-accreditation="toggleInlineAccreditation"
      @toggle-inline-carta="toggleInlineCarta"
      @download-doc="downloadDoc"
      @soft-delete="handleSoftDelete"
      @download-pdf="downloadProjectPdf"
      @open-disapprove="openDisapproveDialog"
      @validate-accreditation="handleValidateAccreditation"
      @reject="handleReject"
      @approve="handleApprove"
    />

    <ProjectUnapproveModal
      :is-open="isDisapproveModalOpen"
      :project="selectedProject"
      :target-status="disapproveTargetStatus"
      :comments="disapproveComments"
      :is-disapproving="isDisapproving"
      :mutation-pending="mutationPending"
      @close="isDisapproveModalOpen = false"
      @update:target-status="val => disapproveTargetStatus = val"
      @update:comments="val => disapproveComments = val"
      @confirm="handleConfirmDisapprove"
    />

    <DocumentPreviewModal
      :is-open="isPreviewModalOpen"
      :doc="previewDoc"
      :object-url="previewObjectUrl"
      @close="closePreviewModal"
      @download="downloadDoc"
    />
  </UiBasePage>
</template>

<style scoped>
.tecnm-table-responsive {
  overflow-x: auto;
}
</style>
