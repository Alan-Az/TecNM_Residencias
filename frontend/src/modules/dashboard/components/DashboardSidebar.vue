<script setup lang="ts">
import { useAuthStore } from '@/modules/auth'

const authStore = useAuthStore()

defineProps<{
  careersMap: Record<string | number, string>
  selectedCareerFilter: string
  studentProfile: any
  studentInitials: string
  studentFullName: string
  isAccreditationActive: boolean
  isAccreditationProject: boolean
  isAccreditationDenied: boolean
  latestStudentProject: any
  studentTasks: Array<{ text: string; href: string; tag?: string }>
  activeCareerHeadTab: 'jefatura' | 'asesoria'
  effectiveUnassignedCount: number
  effectiveAssignedCount: number
  eligibleStudentsCount: number
  assignmentCoveragePercent: number
  careerAdvisorsCount: number
  advisorWorkloadList: any[]
  filteredAdvisorWorkload: any[]
  assignedStudentsCount: number
  advisorProjectsCount: number
  advisorApprovedOrProgressCount: number
  advisorReviewOrPendingCount: number
}>()

const advisorWorkloadSearch = defineModel<string>('advisorWorkloadSearch', { default: '' })

const emit = defineEmits<{
  'open-workload': [advisorId: number | string]
}>()
</script>

<template>
  <div class="dashboard-sidebar">
    <!-- LATERAL PARA ESTUDIANTE -->
    <template v-if="authStore.currentRole === 'student'">
      <div v-if="studentProfile" class="tecnm-card">
        <div class="dashboard-student-header">
          <div class="dashboard-student-avatar">{{ studentInitials }}</div>
          <div class="dashboard-student-names">
            <h4 class="dashboard-student-name">{{ studentFullName }}</h4>
            <span class="dashboard-student-career">{{ careersMap[studentProfile.careerId] || 'Estudiante' }}</span>
          </div>
        </div>

        <div class="dashboard-student-info-list">
          <div class="dashboard-student-info-item">
            <span class="dashboard-info-label">No. Control:</span>
            <strong class="dashboard-info-val">{{ studentProfile.controlNumber || '—' }}</strong>
          </div>
          <div class="dashboard-student-info-item">
            <span class="dashboard-info-label">Correo:</span>
            <span class="dashboard-info-val dashboard-info-val--email">{{ studentProfile.email || '—' }}</span>
          </div>
          <div class="dashboard-student-info-item">
            <span class="dashboard-info-label">Asesor Asignado:</span>
            <strong class="dashboard-info-val">{{ isAccreditationActive ? 'No aplica (InnovaTecNM)' : (latestStudentProject?.advisorName || 'Por asignar por academia') }}</strong>
          </div>
        </div>

        <div style="margin-top: 1rem; border-top: 1px solid var(--tecnm-border-color); padding-top: 0.875rem;">
          <router-link to="/students/profile" class="tecnm-btn tecnm-btn-outline tecnm-btn-sm" style="width: 100%; justify-content: center;">
            Ver Expediente Completo &rarr;
          </router-link>
        </div>
      </div>

      <div v-if="!isAccreditationProject || isAccreditationDenied" class="tecnm-card" style="margin-top: 1.5rem;">
        <div class="tecnm-card-header">
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon tecnm-header-icon--gold" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m9-.75a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9 3.75h.008v.008H12v-.008Z" />
            </svg>
            <h3 class="tecnm-card-title">Tareas y Avisos</h3>
          </div>
        </div>

        <ul class="list-panel">
          <li v-if="studentTasks.length === 0" class="list-panel-empty">
            Sin tareas pendientes. ¡Vas al corriente con tu residencia!
          </li>
          <li v-for="(task, idx) in studentTasks" v-else :key="idx" class="list-panel-item">
            <router-link :to="task.href" class="list-panel-link">
              <div class="tecnm-task-item">
                <span>{{ task.text }}</span>
                <span v-if="task.tag" class="tecnm-badge tecnm-badge-neutral">{{ task.tag }}</span>
              </div>
            </router-link>
          </li>
        </ul>
      </div>
    </template>

    <!-- LATERAL PARA ASESOR -->
    <template v-else-if="authStore.currentRole === 'advisor'">
      <div class="tecnm-card">
        <div class="tecnm-card-header"><h3 class="tecnm-card-title">Acciones del Asesor</h3></div>
        <div class="tecnm-card-body" style="display: flex; flex-direction: column; gap: 0.75rem;">
          <router-link to="/evaluations" class="tecnm-btn tecnm-btn-secondary" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 6v6h4.5m4.5 0a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
            </svg>
            Registrar Sesión de Bitácora
          </router-link>
          <router-link to="/evaluations/grading" class="tecnm-btn tecnm-btn-primary" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
            </svg>
            Calificar Evaluaciones Parciales
          </router-link>
          <router-link to="/documents" class="tecnm-btn tecnm-btn-outline" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25" />
            </svg>
            Formatos de Evaluación
          </router-link>
        </div>
      </div>
    </template>

    <!-- LATERAL PARA JEFE DE CARRERA -->
    <template v-else-if="authStore.isCareerHead">
      <template v-if="activeCareerHeadTab === 'jefatura'">
        <div class="tecnm-card">
          <div class="tecnm-card-header" style="display: flex; justify-content: space-between; align-items: center;">
            <h3 class="tecnm-card-title">Gestión de Jefatura</h3>
            <span :class="effectiveUnassignedCount === 0 ? 'tecnm-badge tecnm-badge-success' : 'tecnm-badge tecnm-badge-warning'" style="font-size: 0.75rem;">
              {{ assignmentCoveragePercent }}% Cobertura
            </span>
          </div>
          <div class="tecnm-card-body" style="display: flex; flex-direction: column; gap: 0.75rem;">
            <div style="background: var(--color-gray-50); border: 1px solid var(--tecnm-border-color); border-radius: 8px; padding: 0.75rem;">
              <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.35rem; font-size: 0.8rem; font-weight: 600;">
                <span style="color: var(--tecnm-text-primary);">Cobertura de Asesorías</span>
                <span style="color: var(--tecnm-text-secondary);">{{ effectiveAssignedCount }} / {{ eligibleStudentsCount }}</span>
              </div>
              <div style="width: 100%; height: 8px; background-color: var(--color-border); border-radius: 9999px; overflow: hidden; margin-bottom: 0.5rem;">
                <div :style="{ width: `${assignmentCoveragePercent}%`, height: '100%', backgroundColor: assignmentCoveragePercent === 100 ? 'var(--color-success)' : 'var(--color-warning)', transition: 'width 0.4s ease' }"></div>
              </div>
              <div style="display: flex; justify-content: space-between; font-size: 0.75rem; color: var(--tecnm-text-secondary);">
                <span>Asignados: <strong style="color: var(--color-success-text);">{{ effectiveAssignedCount }}</strong></span>
                <span>Pendientes: <strong style="color: var(--color-warning-text);">{{ effectiveUnassignedCount }}</strong></span>
              </div>
            </div>
            <router-link to="/advisors/assignments" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" style="width: 100%; justify-content: flex-start; gap: 0.5rem;">
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M19 7.5v3m0 0v3m0-3h3m-3 0h-3m-2.25-4.125a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0ZM4 19.235v-.11a6.375 6.375 0 0 1 12.75 0v.109A12.318 12.318 0 0 1 10.374 21c-2.331 0-4.512-.645-6.374-1.766Z" />
              </svg>
              Asignación de Asesores
            </router-link>
            <router-link to="/advisors" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" style="width: 100%; justify-content: flex-start; gap: 0.5rem;">
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M18 18.72a9.094 9.094 0 0 0 3.741-.479 3 3 0 0 0-4.682-2.72m.94 3.198.001.031c0 .225-.012.447-.037.666A11.944 11.944 0 0 1 12 21c-2.17 0-4.207-.576-5.963-1.584A6.062 6.062 0 0 1 6 18.719m12 0a5.971 5.971 0 0 0-.941-3.197m0 0A5.995 5.995 0 0 0 12 12.75a5.995 5.995 0 0 0-5.058 2.772m0 0a3 3 0 0 0-4.681 2.72 8.986 8.986 0 0 0 3.74.477m.94-3.197a5.971 5.971 0 0 0-.94 3.197M15 6.75a3 3 0 1 1-6 0 3 3 0 0 1 6 0Zm6 3a2.25 2.25 0 1 1-4.5 0 2.25 2.25 0 0 1 4.5 0Zm-13.5 0a2.25 2.25 0 1 1-4.5 0 2.25 2.25 0 0 1 4.5 0Z" />
              </svg>
              Directorio de Asesores
            </router-link>
            <router-link to="/projects/review" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" style="width: 100%; justify-content: flex-start; gap: 0.5rem;">
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
              </svg>
              Anteproyectos de la Carrera
            </router-link>
          </div>
        </div>

        <div class="tecnm-card" style="margin-top: 1.5rem;">
          <div class="tecnm-card-header" style="display: flex; justify-content: space-between; align-items: center; flex-wrap: gap; gap: 0.5rem;">
            <div>
              <h3 class="tecnm-card-title" style="margin-bottom: 0;">Carga de Asesorías por Docente</h3>
              <div style="font-size: 0.775rem; color: var(--tecnm-text-secondary); margin-top: 0.2rem;">
                {{ careerAdvisorsCount }} docentes adscritos
              </div>
            </div>
            <router-link to="/advisors" class="tecnm-link-action" style="font-size: 0.8rem;">Ver todos &rarr;</router-link>
          </div>

          <div v-if="advisorWorkloadList.length > 3" style="padding: 0.625rem 1rem; border-bottom: 1px solid var(--tecnm-border-color); background: var(--color-gray-50);">
            <input
              v-model="advisorWorkloadSearch"
              type="search"
              placeholder="Filtrar docente por nombre..."
              class="tecnm-form-control tecnm-form-control-sm"
              style="font-size: 0.8rem; height: 2rem;"
            />
          </div>

          <div class="tecnm-card-body tecnm-p-0" style="max-height: 440px; overflow-y: auto;">
            <ul v-if="filteredAdvisorWorkload.length > 0" class="list-panel">
              <li
                v-for="adv in filteredAdvisorWorkload"
                :key="adv.id"
                class="list-panel-item"
                style="display: flex; justify-content: space-between; align-items: center; padding: 0.875rem 1rem; border-bottom: 1px solid var(--tecnm-border-color); gap: 0.75rem; cursor: pointer; transition: background-color 0.15s ease;"
                :title="`Ver residentes asignados a ${adv.name}`"
                @click="emit('open-workload', adv.id)"
              >
                <div style="display: flex; align-items: center; gap: 0.75rem; min-width: 0; flex: 1;">
                  <div style="width: 34px; height: 34px; border-radius: 50%; background: var(--color-primary-subtle); color: var(--color-primary-text); display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 0.75rem; flex-shrink: 0;">
                    {{ adv.initials }}
                  </div>
                  <div style="min-width: 0; flex: 1;">
                    <strong style="font-size: 0.875rem; color: var(--tecnm-text-primary); display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
                      {{ adv.name }}
                    </strong>
                    <div class="tecnm-text-sub" style="font-size: 0.75rem; margin-bottom: 0.25rem;">{{ adv.title || 'Docente TecNM' }}</div>
                    <div style="width: 100%; height: 4px; background: var(--color-border); border-radius: 9999px; overflow: hidden;">
                      <div
                        :style="{
                          width: `${adv.percent}%`,
                          height: '100%',
                          backgroundColor: adv.count >= 5 ? 'var(--color-danger)' : adv.count >= 3 ? 'var(--color-warning)' : 'var(--color-info)',
                          transition: 'width 0.3s ease',
                        }"
                      ></div>
                    </div>
                  </div>
                </div>
                <div style="display: flex; flex-direction: column; align-items: flex-end; gap: 0.2rem; flex-shrink: 0;">
                  <span class="tecnm-badge" :class="adv.count === 0 ? 'tecnm-badge-neutral' : adv.count >= 4 ? 'tecnm-badge-warning' : 'tecnm-badge-primary'" style="font-size: 0.75rem;">
                    {{ adv.count }} {{ adv.count === 1 ? 'residente' : 'residentes' }}
                  </span>
                  <span style="font-size: 0.7rem; color: var(--tecnm-blue-primary); font-weight: 600;">Ver detalle &rarr;</span>
                </div>
              </li>
            </ul>
            <div v-else-if="advisorWorkloadSearch" style="padding: 1.5rem; text-align: center; color: var(--tecnm-text-secondary); font-size: 0.825rem;">
              No se encontraron docentes con "{{ advisorWorkloadSearch }}".
            </div>
            <div v-else style="padding: 1.5rem; text-align: center; color: var(--tecnm-text-secondary); font-size: 0.875rem;">
              No hay asesores registrados en tu academia.
            </div>
          </div>

          <div style="padding: 0.75rem 1rem; background: var(--color-gray-50); border-top: 1px solid var(--tecnm-border-color); display: flex; justify-content: space-between; align-items: center; font-size: 0.8rem;">
            <span style="color: var(--tecnm-text-secondary);">Residentes asignados: <strong>{{ assignedStudentsCount }}</strong></span>
            <router-link to="/advisors" style="color: var(--tecnm-blue-primary); font-weight: 600;">Directorio completo &rarr;</router-link>
          </div>
        </div>
      </template>

      <template v-else>
        <div class="tecnm-card">
          <div class="tecnm-card-header"><h3 class="tecnm-card-title">Acciones de Asesor</h3></div>
          <div class="tecnm-card-body" style="display: flex; flex-direction: column; gap: 0.625rem;">
            <router-link to="/evaluations" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" style="width: 100%; justify-content: flex-start; gap: 0.5rem;">
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M12 6.042A8.967 8.967 0 0 0 6 3.75c-1.052 0-2.062.18-3 .512v14.25A8.987 8.987 0 0 1 6 18c2.305 0 4.408.867 6 2.292m0-14.25a8.966 8.966 0 0 1 6-2.292c1.052 0 2.062.18 3 .512v14.25A8.987 8.987 0 0 0 18 18a8.967 8.967 0 0 0-6 2.292m0-14.25v14.25" />
              </svg>
              Bitácora de Asesorías
            </router-link>
            <router-link to="/evaluations/grading" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" style="width: 100%; justify-content: flex-start; gap: 0.5rem;">
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
              </svg>
              Calificaciones y Actas
            </router-link>
            <router-link to="/projects/review" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" style="width: 100%; justify-content: flex-start; gap: 0.5rem;">
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
              </svg>
              Dictamen de Anteproyectos
            </router-link>
          </div>
        </div>

        <div class="tecnm-card" style="margin-top: 1.5rem;">
          <div class="tecnm-card-header"><h3 class="tecnm-card-title">Resumen de Asesorados</h3></div>
          <div class="tecnm-card-body" style="display: flex; flex-direction: column; gap: 0.75rem;">
            <div style="display: flex; justify-content: space-between; align-items: center; font-size: 0.85rem;">
              <span style="color: var(--tecnm-text-secondary);">Total a cargo:</span>
              <span class="tecnm-badge tecnm-badge-primary">{{ advisorProjectsCount }}</span>
            </div>
            <div style="display: flex; justify-content: space-between; align-items: center; font-size: 0.85rem;">
              <span style="color: var(--tecnm-text-secondary);">En progreso o aprobados:</span>
              <span class="tecnm-badge tecnm-badge-success">{{ advisorApprovedOrProgressCount }}</span>
            </div>
            <div style="display: flex; justify-content: space-between; align-items: center; font-size: 0.85rem;">
              <span style="color: var(--tecnm-text-secondary);">En revisión o borrador:</span>
              <span class="tecnm-badge tecnm-badge-warning">{{ advisorReviewOrPendingCount }}</span>
            </div>
          </div>
        </div>
      </template>
    </template>

    <!-- LATERAL PARA ADMIN / STAFF / VINCULACIÓN / JEFE -->
    <template v-else>
      <div class="tecnm-card">
        <div class="tecnm-card-header"><h3 class="tecnm-card-title">Acciones Rápidas</h3></div>
        <div class="tecnm-card-body" style="display: flex; flex-direction: column; gap: 0.75rem;">
          <router-link v-if="authStore.isAdmin || authStore.hasPermission('students.manage')" to="/students" class="tecnm-btn tecnm-btn-secondary" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M19 7.5v3m0 0v3m0-3h3m-3 0h-3m-2.25-4.125a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0ZM4 19.235v-.11a6.375 6.375 0 0 1 12.75 0v.109A12.318 12.318 0 0 1 10.374 21c-2.331 0-4.512-.645-6.374-1.766Z" />
            </svg>
            Registrar Estudiante
          </router-link>

          <router-link v-if="authStore.isAdmin || authStore.hasRole('departmenthead', 'academic')" to="/advisors/assignments" class="tecnm-btn tecnm-btn-secondary" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M18 18.72a9.094 9.094 0 0 0 3.741-.479 3 3 0 0 0-4.682-2.72m.94 3.198.001.031c0 .225-.012.447-.037.666A11.944 11.944 0 0 1 12 21c-2.17 0-4.207-.576-5.963-1.584A6.062 6.062 0 0 1 6 18.719m12 0a5.971 5.971 0 0 0-.941-3.197m0 0A5.995 5.995 0 0 0 12 12.75" />
            </svg>
            Asignación de Asesores
          </router-link>

          <router-link v-if="authStore.isAdmin || authStore.hasRole('vinculacion')" to="/companies" class="tecnm-btn tecnm-btn-secondary" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 21h16.5M4.5 3h15M5.25 3v18m13.5-18v18M9 6.75h1.5m-1.5 3h1.5m-1.5 3h1.5m3-6H15m-1.5 3H15m-1.5 3H15" />
            </svg>
            Registrar Empresa Receptora
          </router-link>

          <router-link v-if="authStore.isAdmin || authStore.hasRole('departmenthead', 'director', 'academic', 'coordinadora', 'coordinator')" to="/admin/reports" class="tecnm-btn tecnm-btn-outline" style="justify-content: flex-start; gap: 0.5rem;">
            <svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
            </svg>
            Generar Reportes Oficiales
          </router-link>
        </div>
      </div>

      <div class="tecnm-card" style="margin-top: 1.5rem;">
        <div class="tecnm-card-header"><h3 class="tecnm-card-title">Resumen Operativo</h3></div>
        <div class="tecnm-card-body">
          <div style="font-size: 0.85rem; color: var(--tecnm-text-secondary); line-height: 1.5;">
            <div style="display: flex; justify-content: space-between; margin-bottom: 0.5rem;">
              <span>Carrera Activa:</span>
              <strong>{{ selectedCareerFilter === 'all' ? 'Todas las Carreras' : careersMap[selectedCareerFilter] }}</strong>
            </div>
            <div style="display: flex; justify-content: space-between; margin-bottom: 0.5rem;">
              <span>Periodo Académico:</span>
              <strong>Agosto - Diciembre 2026</strong>
            </div>
            <div style="display: flex; justify-content: space-between;">
              <span>Semanas Oficiales:</span>
              <strong>26 Semanas (500 hrs)</strong>
            </div>
          </div>
        </div>
      </div>
    </template>
  </div>
</template>
