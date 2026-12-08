<script setup lang="ts">
import { onMounted } from 'vue'
import { UiBasePage, UiTable } from '@/shared/components'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import TecnmAutocomplete from '@/shared/components/TecnmAutocomplete.vue'
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import DocumentsMatrixPanel from '@/modules/documents/components/DocumentsMatrixPanel.vue'
import DocumentUploadModal from '@/modules/documents/components/DocumentUploadModal.vue'
import DocumentPreviewModal from '@/modules/documents/components/DocumentPreviewModal.vue'
import DocumentReviewStatusModal from '@/modules/documents/components/DocumentReviewStatusModal.vue'
import {
  useDocumentsModule,
  documentTypeLabels,
  formatTecNMDate,
  formatFileSize,
} from '@/modules/documents/composables/useDocumentsModule'

const {
  authStore,
  mutationPending,
  isStudent,
  isAdvisor,
  isStaff,
  canEvaluateThisDoc,
  canAssignAdvisor,
  studentDeadlineInfo,
  viewMode,
  matrixItems,
  matrixLoading,
  matrixPage,
  matrixPageSize,
  matrixTotalCount,
  matrixTotalPages,
  matrixSearch,
  careersList,
  matrixCareerFilter,
  matrixCompletionFilter,
  matrixAdvisorFilter,
  advisorOptions,
  isExportingMatrix,
  currentProject,
  documents,
  isLoading,
  isEmptyState,
  errorMessage,
  alertMessage,
  alertType,
  canViewAdvisorMissingChecklist,
  missingChecklist,
  isLoadingMissingChecklist,
  missingChecklistError,
  loadMissingChecklist,
  cartaAceptacionDoc,
  hasCartaAceptacion,
  currentAdvisorLoad,
  selectedAdvisorId,
  initialAdvisorItem,
  selectedAdvisorCandidate,
  isAssigningAdvisor,
  handleAssignAdvisorInExpediente,
  isProjectCompleted,
  isAccreditationProject,
  isAccreditationUnderReview,
  isAccreditationReturned,
  isAccreditationDenied,
  isProjectPending,
  isProjectDraft,
  isProjectRejected,
  isProjectApproved,
  hasApprovedFormato29,
  hasApprovedFormato29v2,
  hasApprovedFormato30,
  hasApprovedCartaTerminacion,
  activeAdvancesCount,
  hasMinAdvances,
  nextAdvanceNumber,
  nextAdvanceLabel,
  advanceOptionsList,
  canUploadProyectoFinal,
  isProjectReadOnly,
  canUploadDocument,
  isAdvanceDoc,
  pageNumber,
  pageSize,
  totalCount,
  totalPages,
  sortBy,
  sortDir,
  includeInactive,
  isUploadModalOpen,
  isPreviewModalOpen,
  isStatusModalOpen,
  isSubmitting,
  uploadForm,
  uploadInitialProject,
  uploadPreviewUrl,
  uploadPreviewType,
  previewDoc,
  previewObjectUrl,
  statusForm,
  selectedProjectText,
  projectStatusBadgeClass,
  projectStatusLabel,
  loadMatrix,
  onMatrixPageChange,
  handleMatrixSearch,
  handleExportMatrixExcel,
  openProjectDetail,
  backToMatrix,
  initPage,
  loadDocuments,
  openProjectPicker,
  toggleSort,
  changePage,
  openUploadModal,
  closeUploadModal,
  openResubmitModal,
  onFileSelected,
  handleUploadSubmit,
  openPreviewModal,
  closePreviewModal,
  downloadDocument,
  openStatusModal,
  closeStatusModal,
  openAdvisorUpdateModal,
  handleSaveStatus,
  handleDeleteDocument,
  handleOpenAudit,
  canConvertToCarta,
  canConvertThisDoc,
  handleConvertToCarta,
} = useDocumentsModule()

onMounted(() => {
  initPage()
})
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
      <button type="button" class="tecnm-alert-close" aria-label="Cerrar" @click="alertMessage = ''">&times;</button>
    </div>

    <div class="tecnm-actions-bar">
      <div>
        <h1 class="tecnm-page-title">Expediente Digital de Residencia Profesional</h1>
        <p class="tecnm-page-subtitle">Carga, visualización y dictaminación de documentos oficiales</p>
      </div>
      <div class="tecnm-page-actions">
        <button
          v-if="!isStudent && viewMode === 'detail'"
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="backToMatrix"
        >
          &larr; Ver Lista General
        </button>
        <button
          v-if="!isStudent"
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="openProjectPicker"
        >
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
            <path stroke-linecap="round" stroke-linejoin="round" d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z" />
          </svg>
          <span>Abrir búsqueda</span>
        </button>
        <span v-if="!isStudent" class="tecnm-page-actions-divider" aria-hidden="true"></span>
        <button
          v-if="!authStore.isReadOnly && canUploadDocument"
          id="openUploadModalBtn"
          type="button"
          class="tecnm-btn tecnm-btn-primary"
          @click="openUploadModal"
        >
          + Subir Documento
        </button>
      </div>
    </div>

    <template v-if="isStudent">
      <template v-if="isAccreditationProject">
        <div v-if="isProjectApproved" class="tecnm-alert tecnm-alert-success" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Anteproyecto Validado por InnovaTecNM Nacional:</strong> Tu constancia oficial fue aprobada por la Jefatura. Tu asesor académico asignado dará seguimiento a tus entregas de formatos y reportes ordinarios.</span>
        </div>
        <div v-else-if="isAccreditationReturned" class="tecnm-alert tecnm-alert-warning" role="alert" style="margin-bottom: 1rem;">
          <div class="tecnm-d-flex tecnm-justify-between tecnm-align-center tecnm-flex-wrap tecnm-gap-2">
            <span><strong>Constancia de InnovaTecNM Nacional con Observaciones:</strong> La Jefatura de Carrera solicitó correcciones a tu constancia: <em>{{ currentProject?.reviewComments }}</em>.</span>
            <router-link to="/dashboard" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm">
              Sustituir en el Panel &rarr;
            </router-link>
          </div>
        </div>
        <div v-else-if="isAccreditationUnderReview" class="tecnm-alert tecnm-alert-info" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Trámite de InnovaTecNM Nacional en Revisión:</strong> Tu constancia oficial está siendo analizada por la Jefatura de Carrera. Al ser aprobada, se asignará tu asesor académico y se habilitarán los formatos ordinarios de residencia.</span>
        </div>
        <div v-else-if="isAccreditationDenied" class="tecnm-alert tecnm-alert-danger" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Acreditación por InnovaTecNM No Aprobada:</strong> Tu constancia no fue validada. Se han reactivado las opciones ordinarias y la entrega de formatos.</span>
        </div>
      </template>

      <template v-else>
        <div v-if="isProjectCompleted" class="tecnm-alert tecnm-alert-success" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Expediente Digital Concluido:</strong> Este proyecto de residencia profesional ha sido finalizado. Puedes consultar y descargar todos los documentos y evidencias registradas.</span>
        </div>
        <div v-else-if="isProjectPending" class="tecnm-alert tecnm-alert-info" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Anteproyecto en Dictamen:</strong> Tu solicitud se encuentra en revisión. Ya puedes subir tu <strong>Carta de Aceptación</strong> para que el Jefe de Carrera la revise. Los formatos restantes se habilitarán tras la aprobación.</span>
        </div>
        <div v-else-if="isProjectDraft" class="tecnm-alert tecnm-alert-info" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Anteproyecto en Borrador:</strong> Puedes subir tu <strong>Carta de Aceptación</strong> desde aquí o revisar tu solicitud en <router-link to="/projects/proposal"><strong>Solicitud de Anteproyecto</strong></router-link>.</span>
        </div>
        <div v-else-if="isProjectRejected" class="tecnm-alert tecnm-alert-warning" role="alert" style="margin-bottom: 1rem;">
          <span><strong>Anteproyecto con Observaciones:</strong> Puedes subir una versión corregida de tu <strong>Carta de Aceptación</strong> o atender las observaciones en tu <router-link to="/projects/proposal"><strong>Solicitud de Anteproyecto</strong></router-link>.</span>
        </div>
      </template>

      <div v-if="!currentProject && !isLoading" class="tecnm-alert tecnm-alert-info" role="alert" style="margin-bottom: 1rem; display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem;">
        <span><strong>Sin Anteproyecto Registrado:</strong> Aún no cuentas con un anteproyecto para consultar el expediente digital.</span>
        <router-link to="/projects/proposal" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm">
          + Registrar Solicitud de Anteproyecto
        </router-link>
      </div>
    </template>

    <DocumentsMatrixPanel
      v-if="!isStudent && viewMode === 'matrix'"
      v-model:matrix-search="matrixSearch"
      v-model:matrix-career-filter="matrixCareerFilter"
      v-model:matrix-completion-filter="matrixCompletionFilter"
      v-model:matrix-advisor-filter="matrixAdvisorFilter"
      :matrix-items="matrixItems"
      :matrix-loading="matrixLoading"
      :matrix-page="matrixPage"
      :matrix-page-size="matrixPageSize"
      :matrix-total-count="matrixTotalCount"
      :matrix-total-pages="matrixTotalPages"
      :careers-list="careersList"
      :advisor-options="advisorOptions"
      :is-exporting-matrix="isExportingMatrix"
      :is-career-head="authStore.isCareerHead"
      :is-advisor-role="authStore.hasRole('advisor')"
      @search="handleMatrixSearch"
      @export="handleExportMatrixExcel"
      @open-detail="openProjectDetail"
      @page-change="onMatrixPageChange"
      @load-matrix="loadMatrix"
    />

    <template v-if="isStudent || viewMode === 'detail'">
      <div v-if="!isStudent" class="tecnm-mb-3">
        <button type="button" class="tecnm-btn tecnm-btn-outline tecnm-btn-sm" @click="backToMatrix">
          &larr; Volver a la Lista General de Alumnos y Archivos
        </button>
      </div>

      <div
        v-if="isStudent && studentDeadlineInfo.isDocumentBlocked"
        class="tecnm-card tecnm-mb-3"
        style="border-left: 5px solid var(--color-danger-strong); background: var(--color-danger-bg);"
      >
        <div class="tecnm-card-body" style="display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 1rem;">
          <div style="display: flex; align-items: center; gap: 0.75rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" fill="none" viewBox="0 0 24 24" stroke="var(--color-danger-text)" stroke-width="2">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m-9.303 3.376c-.866 1.5.217 3.374 1.948 3.374h14.71c1.73 0 2.813-1.874 1.948-3.374L13.949 3.378c-.866-1.5-3.032-1.5-3.898 0L2.697 16.126ZM12 15.75h.007v.008H12v-.008Z" />
            </svg>
            <div>
              <strong style="color: var(--color-danger-text); font-size: 1rem;">Entrega Retrasada: Sistema Restringido</strong>
              <p style="margin: 0.25rem 0 0 0; color: var(--color-danger-text); font-size: 0.875rem;">
                {{ studentDeadlineInfo.blockedReason || 'La fecha límite de formatos obligatorios ha vencido. Sus operaciones se limitan a subir o corregir los formatos pendientes.' }}
              </p>
            </div>
          </div>
          <button type="button" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" @click="openUploadModal">
            Subir Formato Requerido
          </button>
        </div>
      </div>

      <div v-if="currentProject" class="tecnm-card" style="margin-bottom: 1.25rem; border: 1px solid var(--tecnm-border-color);">
        <div class="tecnm-card-header" style="background: var(--color-bg-light); padding: 0.75rem 1.25rem; display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem;">
          <h3 class="tecnm-card-title" style="font-size: 0.95rem; margin: 0; display: flex; align-items: center; gap: 0.5rem;">
            <span>Asesor Académico Asignado</span>
          </h3>
          <span v-if="currentProject.advisorName && currentAdvisorLoad !== null" class="tecnm-badge tecnm-badge-info" style="font-size: 0.8rem;">
            Carga docente: {{ currentAdvisorLoad }} alumno{{ currentAdvisorLoad === 1 ? '' : 's' }}
          </span>
        </div>
        <div class="tecnm-card-body" style="padding: 1rem 1.25rem;">
          <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 1rem; align-items: center;">
            <div>
              <div class="tecnm-text-muted" style="font-size: 0.75rem; text-transform: uppercase; font-weight: 600; margin-bottom: 0.25rem;">
                Docente Asesor
              </div>
              <div style="display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
                <span v-if="currentProject.advisorName" class="tecnm-badge tecnm-badge-success" style="font-size: 0.88rem;">
                  {{ currentProject.advisorName }}
                </span>
                <span v-else class="tecnm-badge tecnm-badge-warning" style="font-size: 0.88rem;">
                  Pendiente de Asignación
                </span>
                <span v-if="cartaAceptacionDoc" class="tecnm-badge tecnm-badge-outline" style="font-size: 0.75rem;">
                  Carta Aceptación: {{ cartaAceptacionDoc.status === 'approved' ? 'Aprobada' : 'Cargada' }}
                </span>
              </div>
            </div>

            <div v-if="canAssignAdvisor">
              <template v-if="cartaAceptacionDoc">
                <div style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
                  <div style="flex: 1; min-width: 220px;">
                    <TecnmAutocomplete
                      v-model="selectedAdvisorId"
                      endpoint="/v1/advisors"
                      global-search-source="ADVISORS"
                      placeholder="Buscar docente asesor..."
                      :initial-item="initialAdvisorItem || undefined"
                      @select="(item: any) => selectedAdvisorCandidate = item"
                      @clear="selectedAdvisorCandidate = null"
                    />
                  </div>
                  <button
                    type="button"
                    class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
                    :disabled="mutationPending || isAssigningAdvisor || !selectedAdvisorId || Number(selectedAdvisorId) === Number(currentProject.advisorId)"
                    @click="handleAssignAdvisorInExpediente"
                  >
                    {{ currentProject.advisorName ? 'Cambiar Asesor' : 'Asignar Asesor' }}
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
              </template>
              <div v-else class="tecnm-text-muted" style="font-size: 0.82rem;">
                <em>La asignación de asesor se habilitará al contar con la Carta de Aceptación en el expediente.</em>
              </div>
            </div>
          </div>
        </div>
      </div>

      <div
        v-if="canViewAdvisorMissingChecklist && currentProject && (missingChecklist || isLoadingMissingChecklist)"
        id="advisorMissingDocumentsPanel"
        class="tecnm-card tecnm-mb-3"
        style="border-left: 5px solid var(--tecnm-blue-primary); background: var(--color-surface-white); box-shadow: 0 2px 6px rgba(0,0,0,0.06); margin-bottom: 1.25rem;"
      >
        <div class="tecnm-card-header" style="background: var(--color-bg-light); padding: 0.75rem 1.25rem; display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem;">
          <div style="display: flex; align-items: center; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="none" viewBox="0 0 24 24" stroke="var(--tecnm-blue-primary)" stroke-width="2">
              <path stroke-linecap="round" stroke-linejoin="round" d="M9 12h3.75M9 15h3.75M9 18h3.75m3 .75H18a2.25 2.25 0 0 0 2.25-2.25V6.108c0-1.135-.845-2.098-1.976-2.192a48.424 48.424 0 0 0-1.123-.08m-5.801 0c-.065.21-.1.433-.1.664 0 .414.336.75.75.75h4.5a.75.75 0 0 0 .75-.75 2.25 2.25 0 0 0-.1-.664m-5.8 0A2.251 2.251 0 0 1 13.5 2.25H15c1.012 0 1.867.668 2.15 1.586m-5.8 0c-.376.023-.75.05-1.124.08C9.095 4.01 8.25 4.973 8.25 6.108V8.25m0 0H4.875c-.621 0-1.125.504-1.125 1.125v11.25c0 .621.504 1.125 1.125 1.125h9.75c.621 0 1.125-.504 1.125-1.125V9.375c0-.621-.504-1.125-1.125-1.125H8.25ZM6.75 12h.008v.008H6.75V12Zm0 3h.008v.008H6.75V15Zm0 3h.008v.008H6.75V18Z" />
            </svg>
            <h3 class="tecnm-card-title" style="font-size: 0.95rem; margin: 0; font-weight: 700; color: var(--color-text-primary);">
              Control de Asesor: Documentos Pendientes de Subir por el Alumno
            </h3>
          </div>
          <div v-if="missingChecklist" style="display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap;">
            <span v-if="missingChecklist.isComplete" class="tecnm-badge tecnm-badge-success" style="font-weight: 600;">
              ✓ Expediente Completo ({{ missingChecklist.totalUploaded }}/{{ missingChecklist.totalRequired }})
            </span>
            <span v-else class="tecnm-badge tecnm-badge-warning" style="font-weight: 600;">
              {{ missingChecklist.totalMissing }} {{ missingChecklist.totalMissing === 1 ? 'documento pendiente' : 'documentos pendientes' }} por subir
            </span>
            <button
              type="button"
              class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm"
              style="padding: 0.2rem 0.5rem; font-size: 0.78rem;"
              title="Recargar comprobación"
              :disabled="isLoadingMissingChecklist"
              @click="loadMissingChecklist"
            >
              🔄 Actualizar
            </button>
          </div>
        </div>

        <div class="tecnm-card-body" style="padding: 1rem 1.25rem;">
          <div v-if="isLoadingMissingChecklist" class="tecnm-text-muted" style="padding: 0.5rem; font-size: 0.88rem;">
            Verificando documentos obligatorios del alumno...
          </div>
          <div v-else-if="missingChecklistError" class="tecnm-text-danger" style="font-size: 0.88rem;">
            {{ missingChecklistError }}
          </div>
          <div v-else-if="missingChecklist">
            <div
              v-if="missingChecklist.isComplete"
              style="display: flex; align-items: center; gap: 0.75rem; background: var(--color-success-bg); border: 1px solid var(--color-success-border); border-radius: 8px; padding: 0.75rem 1rem;"
            >
              <span style="font-size: 1.25rem;">🎉</span>
              <div>
                <strong style="color: var(--color-success-text); font-size: 0.9rem;">El alumno ha subido todos los documentos requeridos de su residencia.</strong>
                <p style="margin: 0; font-size: 0.8rem; color: var(--color-success-text);">
                  Todos los formatos de seguimiento y entregables oficiales se encuentran registrados y al corriente en el expediente digital.
                </p>
              </div>
            </div>

            <div v-else>
              <div style="font-size: 0.85rem; color: var(--color-gray-600); margin-bottom: 0.75rem;">
                Los siguientes documentos obligatorios <strong>aún NO han sido entregados</strong> o requieren corrección por parte del alumno:
              </div>

              <div style="display: grid; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); gap: 0.75rem;">
                <div
                  v-for="item in missingChecklist.missingDocuments"
                  :key="item.documentType"
                  style="border: 1px solid var(--color-border); border-radius: 6px; padding: 0.75rem; background: var(--color-bg-light); display: flex; flex-direction: column; justify-content: space-between; gap: 0.5rem;"
                  :style="item.isOverdue ? 'border-color: var(--color-danger-border); background: var(--color-danger-bg);' : ''"
                >
                  <div>
                    <div style="display: flex; justify-content: space-between; align-items: flex-start; gap: 0.5rem; margin-bottom: 0.25rem;">
                      <span style="font-weight: 600; font-size: 0.88rem; color: var(--color-text-primary);">{{ item.name }}</span>
                      <span class="tecnm-badge" :class="item.isOverdue ? 'tecnm-badge-danger' : 'tecnm-badge-warning'" style="font-size: 0.7rem; white-space: nowrap;">
                        {{ item.isOverdue ? 'Vencido' : 'Faltante' }}
                      </span>
                    </div>
                    <p style="margin: 0; font-size: 0.78rem; color: var(--color-text-secondary); line-height: 1.35;">{{ item.statusNote }}</p>
                    <div v-if="item.prerequisite" style="margin-top: 0.35rem; font-size: 0.72rem; color: var(--color-text-muted);">
                      <em>Pre-requisito: {{ item.prerequisite }}</em>
                    </div>
                  </div>
                  <div v-if="item.deadline" style="font-size: 0.75rem; color: var(--color-danger-text); font-weight: 500; margin-top: 0.25rem;">
                    Fecha límite: {{ new Date(item.deadline).toLocaleDateString('es-MX') }}
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>

      <div class="tecnm-card">
        <div class="tecnm-card-header">
          <h3 class="tecnm-card-title">Documentos Cargados en el Expediente</h3>
        </div>

        <div class="tecnm-card-toolbar">
          <div id="projectSearchContainer" class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <button
              v-if="!isStudent"
              id="searchProjectBtn"
              type="button"
              class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
              @click="openProjectPicker"
            >
              <svg xmlns="http://www.w3.org/2000/svg" width="14" height="14" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z" />
              </svg>
              <span>Buscar Anteproyecto</span>
            </button>
            <span v-if="currentProject" id="selectedProjectBadge" class="tecnm-badge" :class="projectStatusBadgeClass">
              {{ selectedProjectText }} — [{{ projectStatusLabel }}]
            </span>
          </div>

          <div class="tecnm-toolbar-actions">
            <label v-if="!authStore.isCareerHead" class="tecnm-switch-label">
              <span class="tecnm-switch">
                <input id="documentsIncludeInactiveToggle" v-model="includeInactive" type="checkbox" @change="loadDocuments" />
                <span class="tecnm-switch-slider"></span>
              </span>
              Mostrar inactivos
            </label>
          </div>
        </div>

        <div class="tecnm-card-body">
          <div
            v-if="canConvertToCarta && !hasCartaAceptacion && documents.length > 0 && !isAccreditationProject"
            class="tecnm-card"
            style="margin-bottom: 1rem; padding: 0.75rem 1rem; background: var(--color-warning-bg); border-left: 4px solid var(--tecnm-gold-accent); display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; flex-wrap: wrap;"
          >
            <div style="font-size: 0.88rem; color: var(--color-warning-text);">
              <strong>Atención Jefatura de Carrera:</strong> Este expediente aún no cuenta con <strong>Carta de Aceptación oficial</strong> registrada. Si el estudiante adjuntó la carta bajo otro formato (ej. Dictamen de Aprobación o Solicitud), puede usar el botón <strong>"📄 Convertir a Carta"</strong> en la fila del archivo correspondiente para convertirlo y aprobarlo sin pedirle al alumno que vuelva a subirlo.
            </div>
          </div>

          <UiTable label="Documentos del expediente" class="tecnm-table-responsive">
            <table id="documentsTable" class="tecnm-table tecnm-table-striped">
              <thead>
                <tr>
                  <th
                    data-sort="DocumentType"
                    class="tecnm-sort-th"
                    :class="{ 'tecnm-sort-asc': sortBy.toLowerCase() === 'documenttype' && sortDir === 'asc', 'tecnm-sort-desc': sortBy.toLowerCase() === 'documenttype' && sortDir === 'desc' }"
                    style="cursor: pointer;"
                    @click="toggleSort('DocumentType')"
                  >
                    Tipo de Documento
                  </th>
                  <th
                    data-sort="FileName"
                    class="tecnm-sort-th"
                    :class="{ 'tecnm-sort-asc': sortBy.toLowerCase() === 'filename' && sortDir === 'asc', 'tecnm-sort-desc': sortBy.toLowerCase() === 'filename' && sortDir === 'desc' }"
                    style="cursor: pointer;"
                    @click="toggleSort('FileName')"
                  >
                    Nombre de Archivo
                  </th>
                  <th
                    data-sort="FileSize"
                    class="tecnm-sort-th"
                    :class="{ 'tecnm-sort-asc': sortBy.toLowerCase() === 'filesize' && sortDir === 'asc', 'tecnm-sort-desc': sortBy.toLowerCase() === 'filesize' && sortDir === 'desc' }"
                    style="cursor: pointer;"
                    @click="toggleSort('FileSize')"
                  >
                    Tamaño
                  </th>
                  <th
                    data-sort="UploadedAt"
                    class="tecnm-sort-th"
                    :class="{ 'tecnm-sort-asc': sortBy.toLowerCase() === 'uploadedat' && sortDir === 'asc', 'tecnm-sort-desc': sortBy.toLowerCase() === 'uploadedat' && sortDir === 'desc' }"
                    style="cursor: pointer;"
                    @click="toggleSort('UploadedAt')"
                  >
                    Fecha de Carga
                  </th>
                  <th
                    data-sort="Status"
                    class="tecnm-sort-th"
                    :class="{ 'tecnm-sort-asc': sortBy.toLowerCase() === 'status' && sortDir === 'asc', 'tecnm-sort-desc': sortBy.toLowerCase() === 'status' && sortDir === 'desc' }"
                    style="cursor: pointer;"
                    @click="toggleSort('Status')"
                  >
                    Estado
                  </th>
                  <th>Acciones</th>
                </tr>
              </thead>
              <tbody id="documentsTableBody">
                <tr v-if="isLoading">
                  <td colspan="6" class="tecnm-table-empty">Cargando documentos del expediente...</td>
                </tr>
                <tr v-else-if="isEmptyState || !currentProject">
                  <td colspan="6" style="padding: 3rem 1.5rem; text-align: center;">
                    <div style="max-width: 500px; margin: 0 auto; display: flex; flex-direction: column; align-items: center; gap: 0.75rem;">
                      <div style="width: 54px; height: 54px; border-radius: 50%; background: var(--color-info-badge); color: var(--color-info-text); display: flex; align-items: center; justify-content: center;">
                        <svg xmlns="http://www.w3.org/2000/svg" width="28" height="28" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8">
                          <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m2.25 0H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
                        </svg>
                      </div>
                      <h4 style="margin: 0; font-size: 1.1rem; font-weight: 600; color: var(--color-text-primary);">
                        {{ authStore.isCareerHead ? 'Sin expedientes activos en tu carrera' : 'Sin anteproyecto seleccionado' }}
                      </h4>
                      <p style="margin: 0; font-size: 0.875rem; color: var(--color-text-secondary); line-height: 1.4;">
                        {{ authStore.isCareerHead
                          ? 'No se registran expedientes vigentes de estudiantes de tu carrera con documentos cargados. Los expedientes de proyectos aprobados se reflejarán aquí para tu consulta.'
                          : 'No se encontraron anteproyectos asignados. Puedes buscar manualmente un anteproyecto para consultar o cargar sus documentos.' }}
                      </p>
                      <button
                        v-if="!isStudent"
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        style="margin-top: 0.5rem;"
                        @click="openProjectPicker"
                      >
                        <svg xmlns="http://www.w3.org/2000/svg" width="14" height="14" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                          <path stroke-linecap="round" stroke-linejoin="round" d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z" />
                        </svg>
                        <span>Buscar Anteproyecto</span>
                      </button>
                      <router-link v-else to="/projects/proposal" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" style="margin-top: 0.5rem;">
                        Registrar Solicitud de Anteproyecto
                      </router-link>
                    </div>
                  </td>
                </tr>
                <tr v-else-if="errorMessage">
                  <td colspan="6" class="tecnm-table-empty tecnm-text-danger">{{ errorMessage }}</td>
                </tr>
                <tr v-else-if="documents.length === 0">
                  <td colspan="6" class="tecnm-table-empty">
                    <span v-if="isProjectCompleted">No hay documentos registrados en este expediente concluido.</span>
                    <span v-else-if="isProjectPending">El expediente se habilitará una vez aprobado el anteproyecto.</span>
                    <span v-else>No hay documentos registrados para este proyecto. Haga clic en "+ Subir Documento".</span>
                  </td>
                </tr>
                <tr v-for="doc in documents" v-else :key="doc.id">
                  <td><strong>{{ documentTypeLabels[doc.documentType] || doc.documentType }}</strong></td>
                  <td>{{ doc.fileName }}</td>
                  <td>{{ formatFileSize(doc.fileSize) }}</td>
                  <td>{{ formatTecNMDate(doc.uploadedAt || doc.createdAt) }}</td>
                  <td>
                    <TecnmBadge :status="doc.status" />
                    <div
                      v-if="doc.rejectionReason"
                      style="margin-top: 0.35rem; font-size: 0.8rem; color: var(--color-danger-text); background: var(--color-danger-bg); padding: 0.25rem 0.5rem; border-radius: 4px; border-left: 3px solid var(--color-danger-strong);"
                    >
                      <strong>Observaciones:</strong> {{ doc.rejectionReason }}
                    </div>
                  </td>
                  <td>
                    <div class="tecnm-row-actions">
                      <button
                        v-if="isStudent && (doc.status === 'rejected' || (isProjectRejected && ['carta_aceptacion', 'carta_aprobacion'].includes((doc.documentType || '').toLowerCase())))"
                        type="button"
                        class="tecnm-btn tecnm-btn-warning tecnm-btn-sm"
                        title="Subir corrección de este documento"
                        @click="openResubmitModal(doc)"
                      >
                        ↻ Re-subir
                      </button>
                      <button type="button" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" @click="openPreviewModal(doc)">
                        Vista Previa
                      </button>
                      <button
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        title="Descargar archivo físico"
                        @click="downloadDocument(doc)"
                      >
                        ⬇ Descargar
                      </button>
                      <button v-if="canEvaluateThisDoc(doc)" type="button" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" @click="openStatusModal(doc)">
                        Evaluar
                      </button>
                      <button
                        v-if="canConvertThisDoc(doc)"
                        type="button"
                        class="tecnm-btn tecnm-btn-accent tecnm-btn-sm"
                        title="Convertir este archivo a Carta de Aceptación oficial del estudiante"
                        :disabled="mutationPending || isSubmitting"
                        @click="handleConvertToCarta(doc)"
                      >
                        📄 Convertir a Carta
                      </button>
                      <button
                        v-if="isAdvisor && isAdvanceDoc(doc) && !isProjectReadOnly"
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        title="Subir actualización o corrección editada de este archivo"
                        @click="openAdvisorUpdateModal(doc)"
                      >
                        ✏️ Actualizar Archivo
                      </button>
                      <button v-if="authStore.canSeeAudit" type="button" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" @click="handleOpenAudit(doc)">
                        Auditoría
                      </button>
                      <button
                        v-if="(isStaff || (isAdvisor && isAdvanceDoc(doc))) && !authStore.hasRole('vinculacion')"
                        type="button"
                        class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                        :disabled="mutationPending"
                        @click="handleDeleteDocument(doc)"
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
            v-if="totalPages > 1"
            :current-page="pageNumber"
            :total-pages="totalPages"
            :total-count="totalCount"
            :page-size="pageSize"
            @page-change="changePage"
          />
        </div>
      </div>
    </template>

    <DocumentUploadModal
      :is-open="isUploadModalOpen"
      :mutation-pending="mutationPending"
      :is-submitting="isSubmitting"
      :upload-form="uploadForm"
      :upload-initial-project="uploadInitialProject"
      :upload-preview-url="uploadPreviewUrl"
      :upload-preview-type="uploadPreviewType"
      :is-accreditation-project="isAccreditationProject"
      :is-project-approved="isProjectApproved"
      :is-staff="isStaff"
      :is-student="isStudent"
      :has-carta-aceptacion="hasCartaAceptacion"
      :advance-options-list="advanceOptionsList"
      :next-advance-number="nextAdvanceNumber"
      :next-advance-label="nextAdvanceLabel"
      :student-deadline-info="studentDeadlineInfo"
      :has-min-advances="hasMinAdvances"
      :active-advances-count="activeAdvancesCount"
      :has-approved-formato29="hasApprovedFormato29"
      :has-approved-formato29v2="hasApprovedFormato29v2"
      :has-approved-formato30="hasApprovedFormato30"
      :has-approved-carta-terminacion="hasApprovedCartaTerminacion"
      :can-upload-proyecto-final="canUploadProyectoFinal"
      @close="closeUploadModal"
      @submit="handleUploadSubmit"
      @file-selected="onFileSelected"
    />

    <DocumentPreviewModal
      :is-open="isPreviewModalOpen"
      :preview-doc="previewDoc"
      :preview-object-url="previewObjectUrl"
      @close="closePreviewModal"
      @download="downloadDocument"
    />

    <DocumentReviewStatusModal
      v-model:selected-advisor-id="selectedAdvisorId"
      :is-open="isStatusModalOpen"
      :mutation-pending="mutationPending"
      :is-submitting="isSubmitting"
      :status-form="statusForm"
      :preview-object-url="previewObjectUrl"
      :is-staff="isStaff"
      :advance-options-list="advanceOptionsList"
      :can-assign-advisor="canAssignAdvisor"
      :current-project="currentProject"
      :current-advisor-load="currentAdvisorLoad"
      :initial-advisor-item="initialAdvisorItem"
      :selected-advisor-candidate="selectedAdvisorCandidate"
      :is-assigning-advisor="isAssigningAdvisor"
      @close="closeStatusModal"
      @save="handleSaveStatus"
      @download="downloadDocument"
      @assign-advisor="handleAssignAdvisorInExpediente"
      @select-advisor-candidate="(item: any) => selectedAdvisorCandidate = item"
    />
  </UiBasePage>
</template>
