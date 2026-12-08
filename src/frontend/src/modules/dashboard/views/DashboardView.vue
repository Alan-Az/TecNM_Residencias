<script setup lang="ts">
import { UiBasePage } from '@/shared/components'
import AdvisorWorkloadModal from '@/modules/advisors/components/AdvisorWorkloadModal.vue'
import AccreditationModal from '@/modules/projects/components/AccreditationModal.vue'
import DashboardKpisSection from '@/modules/dashboard/components/DashboardKpisSection.vue'
import DashboardStaffMain from '@/modules/dashboard/components/DashboardStaffMain.vue'
import DashboardStudentMain from '@/modules/dashboard/components/DashboardStudentMain.vue'
import DashboardSidebar from '@/modules/dashboard/components/DashboardSidebar.vue'
import { useDashboard } from '@/modules/dashboard/composables/useDashboard'
import '@/modules/dashboard/styles/dashboard.css'

const {
  authStore,
  CAREERS,
  isLoading,
  alertMessage,
  alertType,
  adminMetrics,
  selectedCareerFilter,
  availableDashboardCareers,
  studentProfile,
  studentDeadlinesInfo,
  completedWeeksCount,
  advisorProjects,
  careerStudents,
  careerAdvisors,
  unassignedStudents,
  assignedStudentsCount,
  effectiveAssignedCount,
  effectiveUnassignedCount,
  eligibleStudentsCount,
  assignmentCoveragePercent,
  selectedAdvisorForModal,
  isWorkloadModalOpen,
  activeCareerHeadTab,
  jefaturaPendingBadge,
  advisorActiveCount,
  advisorApprovedOrProgressCount,
  advisorReviewOrPendingCount,
  collapsedTables,
  toggleTableCollapse,
  pendingAcceptanceList,
  isPendingAcceptanceLoading,
  openAdvisorWorkloadModal,
  advisorWorkloadSearch,
  advisorWorkloadList,
  filteredAdvisorWorkload,
  careerHeadActiveProjects,
  recentUnassignedStudents,
  recentActiveProjects,
  welcomeTitle,
  welcomeDescription,
  isStaff,
  filteredRecentProjects,
  filteredPendingProjects,
  topRecentProjects,
  topPendingProjects,
  topAdvisorProjects,
  topCompanies,
  advisorTotalResidents,
  advisorActiveResidents,
  advisorPendingDictamen,
  advisorCompletedResidents,
  latestStudentProject,
  hasCancelledProjects,
  isAccreditationModalOpen,
  isAccreditationResubmit,
  openAccreditationModal,
  handleAccreditationSuccess,
  isAccreditationProject,
  isAccreditationCompleted,
  isAccreditationReturned,
  isAccreditationDenied,
  isAccreditationUnderReview,
  isAccreditationActive,
  accreditationStatusLabel,
  accreditationStatusBadgeClass,
  studentProgressPercent,
  approvedDocsCount,
  projectStepInfo,
  studentInitials,
  studentFullName,
  studentTasks,
  loadDashboard,
} = useDashboard()
</script>

<template>
  <UiBasePage>
    <div
      v-if="alertMessage"
      class="tecnm-alert"
      :class="`tecnm-alert-${alertType}`"
      role="alert"
    >
      <span>{{ alertMessage }}</span>
      <button type="button" class="tecnm-alert-close" aria-label="Cerrar" @click="alertMessage = ''">&times;</button>
    </div>

    <div class="tecnm-actions-bar">
      <div>
        <h1 id="welcomeTitle" class="tecnm-page-title">{{ welcomeTitle }}</h1>
        <p id="welcomeDescription" class="tecnm-page-subtitle">{{ welcomeDescription }}</p>
      </div>

      <div v-if="authStore.isCareerHead" class="ch-workspace-pills" role="tablist" aria-label="Modo de trabajo">
        <button
          type="button"
          role="tab"
          :aria-selected="activeCareerHeadTab === 'jefatura'"
          class="ch-workspace-btn"
          :class="{ 'ch-workspace-btn--active': activeCareerHeadTab === 'jefatura' }"
          @click="activeCareerHeadTab = 'jefatura'"
        >
          <svg xmlns="http://www.w3.org/2000/svg" class="ch-workspace-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.75" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 21h16.5M4.5 3h15M5.25 3v18m13.5-18v18M9 6.75h1.5m-1.5 3h1.5m-1.5 3h1.5m3-6H15m-1.5 3H15m-1.5 3H15M9 21v-3.375c0-.621.504-1.125 1.125-1.125h3.75c.621 0 1.125.504 1.125 1.125V21" />
          </svg>
          <span class="ch-workspace-label">Gestión de Jefatura</span>
          <span v-if="jefaturaPendingBadge > 0" class="ch-workspace-badge ch-workspace-badge--warning" title="Pendientes de asignación o dictamen">
            {{ jefaturaPendingBadge }}
          </span>
        </button>

        <button
          type="button"
          role="tab"
          :aria-selected="activeCareerHeadTab === 'asesoria'"
          class="ch-workspace-btn"
          :class="{ 'ch-workspace-btn--active': activeCareerHeadTab === 'asesoria' }"
          @click="activeCareerHeadTab = 'asesoria'"
        >
          <svg xmlns="http://www.w3.org/2000/svg" class="ch-workspace-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.75" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
          </svg>
          <span class="ch-workspace-label">Mis Asesorías</span>
          <span v-if="advisorActiveCount > 0" class="ch-workspace-badge ch-workspace-badge--primary" title="Residentes asignados a tu cargo">
            {{ advisorActiveCount }}
          </span>
        </button>
      </div>

      <div v-if="isStaff && !authStore.isCareerHead" class="tecnm-filter-bar">
        <div class="tecnm-filter-container">
          <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-filter-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M12 3c2.755 0 5.455.232 8.083.678.533.09.917.556.917 1.096v1.044a2.25 2.25 0 0 1-.659 1.591l-5.432 5.432a2.25 2.25 0 0 0-.659 1.591v2.927a2.25 2.25 0 0 1-1.244 2.013L9.75 21v-6.568a2.25 2.25 0 0 0-.659-1.591L3.659 7.409A2.25 2.25 0 0 1 3 5.818V4.774c0-.54.384-1.006.917-1.096A48.32 48.32 0 0 1 12 3Z" />
          </svg>
          <select id="dashCareerFilter" v-model="selectedCareerFilter" class="tecnm-filter-select" aria-label="Filtrar por Carrera">
            <option v-if="!authStore.isCoordinator" value="all">Todas las Carreras</option>
            <option v-for="c in availableDashboardCareers" :key="c.id" :value="String(c.id)">{{ c.name }}</option>
          </select>
        </div>
      </div>
    </div>

    <DashboardKpisSection
      :current-role="authStore.currentRole"
      :is-career-head="authStore.isCareerHead"
      :is-department-head-or-academic="authStore.hasRole('departmenthead', 'academic')"
      :is-director-or-coordinator="authStore.currentRole === 'director' || authStore.isCoordinator"
      :active-career-head-tab="activeCareerHeadTab"
      :is-loading="isLoading"
      :admin-metrics="adminMetrics"
      :career-students-count="careerStudents.length"
      :career-advisors-count="careerAdvisors.length"
      :assigned-students-count="assignedStudentsCount"
      :unassigned-students-count="unassignedStudents.length"
      :career-head-active-projects-count="careerHeadActiveProjects.length"
      :advisor-active-count="advisorActiveCount"
      :advisor-approved-or-progress-count="advisorApprovedOrProgressCount"
      :advisor-review-or-pending-count="advisorReviewOrPendingCount"
      :advisor-total-residents="advisorTotalResidents"
      :advisor-active-residents="advisorActiveResidents"
      :advisor-pending-dictamen="advisorPendingDictamen"
      :advisor-completed-residents="advisorCompletedResidents"
      :latest-student-project="latestStudentProject"
      :completed-weeks-count="completedWeeksCount"
      :student-progress-percent="studentProgressPercent"
      :approved-docs-count="approvedDocsCount"
      :student-profile="studentProfile"
    />

    <div class="dashboard-grid">
      <div class="dashboard-main">
        <DashboardStudentMain
          v-if="authStore.currentRole === 'student'"
          :student-deadlines-info="studentDeadlinesInfo"
          :latest-student-project="latestStudentProject"
          :has-cancelled-projects="hasCancelledProjects"
          :is-accreditation-project="isAccreditationProject"
          :is-accreditation-active="isAccreditationActive"
          :is-accreditation-returned="isAccreditationReturned"
          :is-accreditation-under-review="isAccreditationUnderReview"
          :is-accreditation-completed="isAccreditationCompleted"
          :is-accreditation-denied="isAccreditationDenied"
          :accreditation-status-label="accreditationStatusLabel"
          :accreditation-status-badge-class="accreditationStatusBadgeClass"
          :project-step-info="projectStepInfo"
          @open-accreditation="openAccreditationModal"
        />

        <DashboardStaffMain
          v-else
          :current-role="authStore.currentRole"
          :is-career-head="authStore.isCareerHead"
          :is-department-head-or-academic="authStore.hasRole('departmenthead', 'academic')"
          :is-director-or-coordinator="authStore.currentRole === 'director' || authStore.isCoordinator"
          :user-career-id="authStore.userCareerId"
          :active-career-head-tab="activeCareerHeadTab"
          :selected-career-filter="selectedCareerFilter"
          :careers-map="CAREERS"
          :is-loading="isLoading"
          :admin-metrics="adminMetrics"
          :collapsed-tables="collapsedTables"
          :pending-acceptance-list="pendingAcceptanceList"
          :is-pending-acceptance-loading="isPendingAcceptanceLoading"
          :filtered-recent-projects="filteredRecentProjects"
          :filtered-pending-projects="filteredPendingProjects"
          :top-recent-projects="topRecentProjects"
          :top-pending-projects="topPendingProjects"
          :unassigned-students="unassignedStudents"
          :recent-unassigned-students="recentUnassignedStudents"
          :career-head-active-projects="careerHeadActiveProjects"
          :recent-active-projects="recentActiveProjects"
          :advisor-projects="advisorProjects"
          :top-advisor-projects="topAdvisorProjects"
          :top-companies="topCompanies"
          @toggle-collapse="toggleTableCollapse"
        />
      </div>

      <DashboardSidebar
        v-model:advisor-workload-search="advisorWorkloadSearch"
        :careers-map="CAREERS"
        :selected-career-filter="selectedCareerFilter"
        :student-profile="studentProfile"
        :student-initials="studentInitials"
        :student-full-name="studentFullName"
        :is-accreditation-active="isAccreditationActive"
        :is-accreditation-project="isAccreditationProject"
        :is-accreditation-denied="isAccreditationDenied"
        :latest-student-project="latestStudentProject"
        :student-tasks="studentTasks"
        :active-career-head-tab="activeCareerHeadTab"
        :effective-unassigned-count="effectiveUnassignedCount"
        :effective-assigned-count="effectiveAssignedCount"
        :eligible-students-count="eligibleStudentsCount"
        :assignment-coverage-percent="assignmentCoveragePercent"
        :career-advisors-count="careerAdvisors.length"
        :advisor-workload-list="advisorWorkloadList"
        :filtered-advisor-workload="filteredAdvisorWorkload"
        :assigned-students-count="assignedStudentsCount"
        :advisor-projects-count="advisorProjects.length"
        :advisor-approved-or-progress-count="advisorApprovedOrProgressCount"
        :advisor-review-or-pending-count="advisorReviewOrPendingCount"
        @open-workload="openAdvisorWorkloadModal"
      />
    </div>
  </UiBasePage>

  <AdvisorWorkloadModal
    v-model="isWorkloadModalOpen"
    :advisor-id="selectedAdvisorForModal"
    @updated="loadDashboard"
  />

  <AccreditationModal
    v-model="isAccreditationModalOpen"
    :is-resubmit="isAccreditationResubmit"
    :project-id="latestStudentProject?.id"
    :previous-observations="latestStudentProject?.reviewComments || ''"
    @success="handleAccreditationSuccess"
  />
</template>
