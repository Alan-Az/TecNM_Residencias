<script setup lang="ts">
import TecnmKpiCard from '@/shared/components/TecnmKpiCard.vue'
import {
  TOTAL_WEEKS,
  getProjectStatusSpanish,
  getStudentStatusVariant,
} from '@/modules/dashboard/composables/useDashboard'

defineProps<{
  currentRole: string
  isCareerHead: boolean
  isDepartmentHeadOrAcademic: boolean
  isDirectorOrCoordinator: boolean
  activeCareerHeadTab: 'jefatura' | 'asesoria'
  isLoading: boolean
  adminMetrics: any
  careerStudentsCount: number
  careerAdvisorsCount: number
  assignedStudentsCount: number
  unassignedStudentsCount: number
  careerHeadActiveProjectsCount: number
  advisorActiveCount: number
  advisorApprovedOrProgressCount: number
  advisorReviewOrPendingCount: number
  advisorTotalResidents: number
  advisorActiveResidents: number
  advisorPendingDictamen: number
  advisorCompletedResidents: number
  latestStudentProject: any
  completedWeeksCount: number
  studentProgressPercent: number
  approvedDocsCount: number
  studentProfile: any
}>()
</script>

<template>
  <!-- A. KPIs PARA ADMINISTRADOR -->
  <div v-if="currentRole === 'admin'" id="statsSection" class="tecnm-kpis-grid tecnm-kpis-grid--6">
    <TecnmKpiCard
      title="Alumnos Aptos para Residencia"
      :value="adminMetrics.aptStudents ?? 0"
      variant="navy"
      :loading="isLoading"
      to="/students"
      :subtext="`${adminMetrics.totalStudents ?? 0} estudiantes registrados`"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Zm8.25 2.25a2.625 2.625 0 1 1-5.25 0 2.625 2.625 0 0 1 5.25 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Asesores Activos" :value="adminMetrics.activeAdvisors" variant="slate" :loading="isLoading" to="/advisors">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Empresas Receptoras" :value="adminMetrics.activeCompanies ?? 0" variant="indigo" :loading="isLoading" to="/companies">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 21h16.5M4.5 3h15M5.25 3v18m13.5-18v18M9 6.75h1.5m-1.5 3h1.5m-1.5 3h1.5m3-6H15m-1.5 3H15m-1.5 3H15M9 21v-3.375c0-.621.504-1.125 1.125-1.125h3.75c.621 0 1.125.504 1.125 1.125V21" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Proyectos Totales" :value="adminMetrics.totalProjects" variant="navy" :loading="isLoading" to="/projects/review">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Por Dictaminar" :value="adminMetrics.pendingProjects" variant="gold" :loading="isLoading" to="/projects/review">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M12 6v6h4.5m4.5 0a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Residencias Concluidas" :value="adminMetrics.completedResidencies" variant="emerald" :loading="isLoading" to="/projects/review">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>
  </div>

  <!-- B. KPIs PARA JEFE DE DIVISIÓN ACADÉMICA / ACADÉMICO -->
  <div v-else-if="isDepartmentHeadOrAcademic" class="tecnm-kpis-grid tecnm-kpis-grid--4">
    <TecnmKpiCard title="Pendientes de Dictamen" :value="adminMetrics.pendingProjects ?? 0" variant="gold" :loading="isLoading" to="/projects/review" subtext="Requieren resolución de Academia">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m9-.75a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9 3.75h.008v.008H12v-.008Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Residentes Activos" :value="adminMetrics.approvedProjects ?? 0" variant="navy" :loading="isLoading" to="/projects/review" subtext="En proceso de residencia">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Asesores de la División" :value="adminMetrics.activeAdvisors ?? 0" variant="slate" :loading="isLoading" to="/advisors" subtext="Docentes asignables">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Residencias Acreditadas" :value="adminMetrics.completedResidencies ?? 0" variant="emerald" :loading="isLoading" to="/projects/review" subtext="Concluidas con éxito">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>
  </div>

  <!-- B.1 KPIs PARA JEFE DE CARRERA -->
  <template v-else-if="isCareerHead">
    <div v-if="activeCareerHeadTab === 'jefatura'" class="tecnm-kpis-grid tecnm-kpis-grid--4">
      <TecnmKpiCard
        title="Alumnos Aptos para Residencia"
        :value="adminMetrics.aptStudents ?? 0"
        variant="navy"
        :loading="isLoading"
        to="/students"
        :subtext="`${adminMetrics.totalStudents ?? careerStudentsCount ?? 0} alumnos registrados`"
      >
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Zm8.25 2.25a2.625 2.625 0 1 1-5.25 0 2.625 2.625 0 0 1 5.25 0Z" />
          </svg>
        </template>
      </TecnmKpiCard>

      <TecnmKpiCard title="Asesores de la Carrera" :value="adminMetrics.activeAdvisors ?? careerAdvisorsCount ?? 0" variant="slate" :loading="isLoading" to="/advisors" subtext="Docentes adscritos">
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
          </svg>
        </template>
      </TecnmKpiCard>

      <TecnmKpiCard
        title="Alumnos Asignados"
        :value="adminMetrics.studentsWithAdvisor ?? assignedStudentsCount ?? 0"
        variant="gold"
        :loading="isLoading"
        to="/advisors/assignments"
        :subtext="`${adminMetrics.studentsWithoutAdvisor ?? unassignedStudentsCount ?? 0} pendientes por asignar`"
      >
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M19 7.5v3m0 0v3m0-3h3m-3 0h-3m-2.25-4.125a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0ZM4 19.235v-.11a6.375 6.375 0 0 1 12.75 0v.109A12.318 12.318 0 0 1 10.374 21c-2.331 0-4.512-.645-6.374-1.766Z" />
          </svg>
        </template>
      </TecnmKpiCard>

      <TecnmKpiCard
        title="Anteproyectos Activos"
        :value="adminMetrics.totalProjects ?? careerHeadActiveProjectsCount ?? 0"
        variant="emerald"
        :loading="isLoading"
        to="/projects/review"
        :subtext="`${adminMetrics.pendingProjects ?? 0} en dictamen`"
      >
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
          </svg>
        </template>
      </TecnmKpiCard>
    </div>

    <div v-else class="tecnm-kpis-grid tecnm-kpis-grid--4">
      <TecnmKpiCard title="Mis Residentes Asesorados" :value="advisorActiveCount" variant="navy" :loading="isLoading" to="/evaluations" subtext="Alumnos bajo tu asesoría">
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
          </svg>
        </template>
      </TecnmKpiCard>

      <TecnmKpiCard title="Proyectos Activos" :value="advisorApprovedOrProgressCount" variant="emerald" :loading="isLoading" to="/evaluations" subtext="En ejecución o aprobados">
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
          </svg>
        </template>
      </TecnmKpiCard>

      <TecnmKpiCard title="Por Dictaminar / Borradores" :value="advisorReviewOrPendingCount" variant="gold" :loading="isLoading" to="/projects/review" subtext="En revisión o pendientes">
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m9-.75a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9 3.75h.008v.008H12v-.008Z" />
          </svg>
        </template>
      </TecnmKpiCard>

      <TecnmKpiCard title="Seguimiento y Actas" :value="advisorActiveCount" variant="slate" :loading="isLoading" to="/evaluations/grading" subtext="Bitácoras y calificaciones">
        <template #icon>
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M11.35 3.836c-.065.21-.1.433-.1.664 0 .414.336.75.75.75h4.5a.75.75 0 0 0 .75-.75 2.25 2.25 0 0 0-.1-.664m-5.8 0A2.251 2.251 0 0 1 13.5 2.25H15c1.012 0 1.867.668 2.15 1.586m-5.8 0c-.376.023-.75.05-1.124.08C9.095 4.01 8.25 4.973 8.25 6.108V8.25m8.9-4.414c.376.023.75.05 1.124.08 1.131.094 1.976 1.057 1.976 2.192V16.5A2.25 2.25 0 0 1 18 18.75h-2.25m-6-15h2.25m-2.25 0H6.75A2.25 2.25 0 0 0 4.5 6v12a2.25 2.25 0 0 0 2.25 2.25h9.75" />
          </svg>
        </template>
      </TecnmKpiCard>
    </div>
  </template>

  <!-- C. KPIs PARA VINCULACIÓN -->
  <div v-else-if="currentRole === 'vinculacion'" class="tecnm-kpis-grid tecnm-kpis-grid--4">
    <TecnmKpiCard title="Empresas Receptoras" :value="adminMetrics.activeCompanies ?? 0" variant="navy" :loading="isLoading" to="/companies" subtext="Convenios y sedes activas">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 21h16.5M4.5 3h15M5.25 3v18m13.5-18v18M9 6.75h1.5m-1.5 3h1.5m-1.5 3h1.5m3-6H15m-1.5 3H15m-1.5 3H15M9 21v-3.375c0-.621.504-1.125 1.125-1.125h3.75c.621 0 1.125.504 1.125 1.125V21" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Proyectos Dictaminados" :value="adminMetrics.approvedProjects ?? 0" variant="emerald" :loading="isLoading" to="/projects/review" subtext="Listos para carta de presentación">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard
      title="Alumnos Aptos para Residencia"
      :value="adminMetrics.aptStudents ?? 0"
      variant="slate"
      :loading="isLoading"
      to="/students"
      :subtext="`${adminMetrics.totalStudents ?? 0} registrados en vinculación`"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Residencias Liberadas" :value="adminMetrics.completedResidencies ?? 0" variant="indigo" :loading="isLoading" to="/projects/review" subtext="Con carta de liberación">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
        </svg>
      </template>
    </TecnmKpiCard>
  </div>

  <!-- D. KPIs PARA DIRECTOR Y COORDINADORA -->
  <div v-else-if="isDirectorOrCoordinator" class="tecnm-kpis-grid tecnm-kpis-grid--4">
    <TecnmKpiCard
      title="Alumnos Aptos para Residencia"
      :value="adminMetrics.aptStudents ?? 0"
      variant="navy"
      :loading="isLoading"
      to="/students"
      :subtext="`${adminMetrics.totalStudents ?? 0} matrícula total registrada`"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard
      title="Eficiencia Terminal"
      :value="adminMetrics.totalProjects > 0 ? `${Math.round(((adminMetrics.completedResidencies || 0) / adminMetrics.totalProjects) * 100)}%` : '—'"
      variant="emerald"
      :loading="isLoading"
      to="/reports"
      subtext="Tasa de acreditación"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M2.25 18 9 11.25l4.306 4.306a11.95 11.95 0 0 1 5.814-5.518l2.74-1.22m0 0-5.94-2.281m5.94 2.28-2.28 5.941" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Empresas Vinculadas" :value="adminMetrics.activeCompanies ?? 0" variant="indigo" :loading="isLoading" to="/companies" subtext="Sectores productivos">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 21h16.5M4.5 3h15M5.25 3v18m13.5-18v18M9 6.75h1.5m-1.5 3h1.5m-1.5 3h1.5m3-6H15m-1.5 3H15m-1.5 3H15M9 21v-3.375c0-.621.504-1.125 1.125-1.125h3.75c.621 0 1.125.504 1.125 1.125V21" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Cuerpo Docente Asesor" :value="adminMetrics.activeAdvisors ?? 0" variant="slate" :loading="isLoading" to="/advisors" subtext="Asesores internos activos">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
        </svg>
      </template>
    </TecnmKpiCard>
  </div>

  <!-- E. KPIs PARA ASESOR ACADÉMICO -->
  <div v-else-if="currentRole === 'advisor'" id="advisorStatsSection" class="tecnm-kpis-grid tecnm-kpis-grid--4">
    <TecnmKpiCard title="Residentes Asignados" :value="advisorTotalResidents" variant="navy" :loading="isLoading" to="/evaluations" subtext="Bajo tu asesoría técnica">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Residencias Activas" :value="advisorActiveResidents" variant="slate" :loading="isLoading" to="/evaluations" subtext="En desarrollo de 26 semanas">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M6.75 3v2.25M17.25 3v2.25M3 18.75V7.5a2.25 2.25 0 0 1 2.25-2.25h13.5A2.25 2.25 0 0 1 21 7.5v11.25m-18 0A2.25 2.25 0 0 0 5.25 21h13.5A2.25 2.25 0 0 0 21 18.75m-18 0v-7.5A2.25 2.25 0 0 1 5.25 9h13.5A2.25 2.25 0 0 1 21 11.25v7.5" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="En Dictamen / Revisión" :value="advisorPendingDictamen" variant="gold" :loading="isLoading" to="/projects/review" subtext="Anteproyectos por revisar">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M12 6v6h4.5m4.5 0a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Residencias Concluidas" :value="advisorCompletedResidents" variant="emerald" :loading="isLoading" to="/evaluations/grading" subtext="Evaluadas y acreditadas">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
      </template>
    </TecnmKpiCard>
  </div>

  <!-- F. KPIs PARA ESTUDIANTE -->
  <div v-else-if="currentRole === 'student'" id="statsSection" class="tecnm-kpis-grid tecnm-kpis-grid--4">
    <TecnmKpiCard
      title="Estado Anteproyecto"
      :value="latestStudentProject ? getProjectStatusSpanish(latestStudentProject.status) : 'Sin Registro'"
      :variant="getStudentStatusVariant(latestStudentProject?.status)"
      :loading="isLoading"
      to="/projects/proposal"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
        </svg>
      </template>
      <template #subtext>
        <span v-if="latestStudentProject">{{ latestStudentProject.title }}</span>
        <span v-else>Inicia tu propuesta</span>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard
      title="Semanas Completadas"
      :value="`${completedWeeksCount} / ${TOTAL_WEEKS}`"
      variant="slate"
      :loading="isLoading"
      to="/activities/schedule"
      :subtext="`${studentProgressPercent}% del periodo cumplido`"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M6.75 3v2.25M17.25 3v2.25M3 18.75V7.5a2.25 2.25 0 0 1 2.25-2.25h13.5A2.25 2.25 0 0 1 21 7.5v11.25m-18 0A2.25 2.25 0 0 0 5.25 21h13.5A2.25 2.25 0 0 0 21 18.75m-18 0v-7.5A2.25 2.25 0 0 1 5.25 9h13.5A2.25 2.25 0 0 1 21 11.25v7.5" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard title="Documentos Aprobados" :value="approvedDocsCount" variant="emerald" :loading="isLoading" to="/documents" subtext="Del expediente digital">
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M2.25 12.75V12A2.25 2.25 0 0 1 4.5 9.75h15A2.25 2.25 0 0 1 21.75 12v.75m-8.69-6.44-2.12-2.12a1.5 1.5 0 0 0-1.061-.44H4.5A2.25 2.25 0 0 0 2.25 6v12a2.25 2.25 0 0 0 2.25 2.25h15A2.25 2.25 0 0 0 21.75 18V9a2.25 2.25 0 0 0-2.25-2.25h-5.379a1.5 1.5 0 0 1-1.06-.44Z" />
        </svg>
      </template>
    </TecnmKpiCard>

    <TecnmKpiCard
      title="Promedio General"
      :value="studentProfile?.gpa != null ? Number(studentProfile.gpa).toFixed(1) : '—'"
      variant="gold"
      :loading="isLoading"
      subtext="Calificación acumulada"
    >
      <template #icon>
        <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M11.48 3.499a.562.562 0 0 1 1.04 0l2.125 5.111a.563.563 0 0 0 .475.345l5.518.442c.499.04.701.663.321.988l-4.204 3.602a.563.563 0 0 0-.182.557l1.285 5.385a.562.562 0 0 1-.84.61l-4.725-2.885a.562.562 0 0 0-.586 0L6.982 20.54a.562.562 0 0 1-.84-.61l1.285-5.386a.562.562 0 0 0-.182-.557l-4.204-3.602a.562.562 0 0 1 .321-.988l5.518-.442a.563.563 0 0 0 .475-.345L11.48 3.5Z" />
        </svg>
      </template>
    </TecnmKpiCard>
  </div>
</template>
