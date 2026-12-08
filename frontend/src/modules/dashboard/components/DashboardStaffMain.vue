<script setup lang="ts">
import { UiTable } from '@/shared/components'
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import {
  TOTAL_WEEKS,
  formatTecNMDate,
  getProjectWeekProgress,
  getProjectWeekPercent,
} from '@/modules/dashboard/composables/useDashboard'

defineProps<{
  currentRole: string
  isCareerHead: boolean
  isDepartmentHeadOrAcademic: boolean
  isDirectorOrCoordinator: boolean
  userCareerId: number | string | null | undefined
  activeCareerHeadTab: 'jefatura' | 'asesoria'
  selectedCareerFilter: string
  careersMap: Record<string | number, string>
  isLoading: boolean
  adminMetrics: any
  collapsedTables: Record<string, boolean>
  pendingAcceptanceList: any[]
  isPendingAcceptanceLoading: boolean
  filteredRecentProjects: any[]
  filteredPendingProjects: any[]
  topRecentProjects: any[]
  topPendingProjects: any[]
  unassignedStudents: any[]
  recentUnassignedStudents: any[]
  careerHeadActiveProjects: any[]
  recentActiveProjects: any[]
  advisorProjects: any[]
  topAdvisorProjects: any[]
  topCompanies: any[]
}>()

const emit = defineEmits<{
  'toggle-collapse': [key: string]
}>()
</script>

<template>
  <!-- SEGUIMIENTO: ALUMNOS SIN CARTA DE ACEPTACIÓN -->
  <div v-if="currentRole !== 'student'" class="tecnm-card tecnm-mb-4">
    <div class="tecnm-card-header">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m9-.75a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9 3.75h.008v.008H12v-.008Z" />
        </svg>
        <h3 class="tecnm-card-title">
          Seguimiento: Alumnos sin Carta de Aceptación
          <span v-if="selectedCareerFilter !== 'all'" class="tecnm-card-subtitle-tag">
            ({{ careersMap[selectedCareerFilter] }})
          </span>
        </h3>
      </div>
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <router-link to="/documents" class="tecnm-link-action">Ir a Expediente Digital &rarr;</router-link>
        <button
          type="button"
          class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm"
          style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;"
          :title="collapsedTables.pendingAcceptance ? 'Expandir tabla' : 'Colapsar tabla'"
          @click="emit('toggle-collapse', 'pendingAcceptance')"
        >
          <span>{{ collapsedTables.pendingAcceptance ? 'Mostrar' : 'Ocultar' }}</span>
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.pendingAcceptance ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
            <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
          </svg>
        </button>
      </div>
    </div>
    <div v-show="!collapsedTables.pendingAcceptance" class="tecnm-card-body tecnm-p-0">
      <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
        <table class="tecnm-table tecnm-table-striped">
          <thead>
            <tr>
              <th>Estudiante</th>
              <th>Proyecto y Empresa</th>
              <th>Carrera</th>
              <th>Asesor Asignado</th>
              <th>Estatus de Entrega</th>
              <th style="text-align: right;">Acción</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="isPendingAcceptanceLoading">
              <td colspan="6" class="tecnm-table-empty">Consultando alumnos pendientes de carta de aceptación...</td>
            </tr>
            <tr v-else-if="pendingAcceptanceList.length === 0">
              <td colspan="6" class="tecnm-table-empty" style="color: var(--tecnm-success);">
                ✓ Todos los alumnos con residencia activa han entregado su Carta de Aceptación.
              </td>
            </tr>
            <tr v-for="item in pendingAcceptanceList" v-else :key="item.projectId">
              <td>
                <strong>{{ item.studentName }}</strong>
                <div class="tecnm-text-sub">Ctrl: {{ item.studentControlNumber }}</div>
              </td>
              <td>
                <div class="tecnm-project-title-cell">{{ item.projectTitle }}</div>
                <div class="tecnm-text-sub">{{ item.companyName || 'Empresa Receptora' }}</div>
              </td>
              <td><span>{{ item.careerName || careersMap[item.careerId] || '—' }}</span></td>
              <td>
                <div v-if="item.advisorName"><strong style="color: var(--tecnm-blue-primary);">{{ item.advisorName }}</strong></div>
                <span v-else class="tecnm-badge tecnm-badge-secondary" style="font-size: 0.75rem;">Sin asignar</span>
              </td>
              <td>
                <span class="tecnm-badge tecnm-badge-warning" style="font-weight: 600;">No ha subido su carta</span>
              </td>
              <td style="text-align: right;">
                <router-link :to="{ path: '/documents', query: { projectId: item.projectId } }" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm">
                  Expediente
                </router-link>
              </td>
            </tr>
          </tbody>
        </table>
      </UiTable>
    </div>
  </div>

  <!-- VISTA ADMIN -->
  <template v-if="currentRole === 'admin'">
    <div id="contentCard" class="tecnm-card">
      <div class="tecnm-card-header">
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
          </svg>
          <h3 class="tecnm-card-title">
            Anteproyectos Recientes
            <span v-if="selectedCareerFilter !== 'all'" class="tecnm-card-subtitle-tag">({{ careersMap[selectedCareerFilter] }})</span>
          </h3>
        </div>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <router-link to="/projects/review" class="tecnm-link-action">Ver todos ({{ filteredRecentProjects.length }}) &rarr;</router-link>
          <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.adminRecent ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'adminRecent')">
            <span>{{ collapsedTables.adminRecent ? 'Mostrar' : 'Ocultar' }}</span>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.adminRecent ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
              <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
            </svg>
          </button>
        </div>
      </div>
      <div v-show="!collapsedTables.adminRecent" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Título del Proyecto</th>
                <th>Estudiante</th>
                <th>Fecha</th>
                <th>Estado</th>
              </tr>
            </thead>
            <tbody>
              <tr v-if="isLoading"><td colspan="4" class="tecnm-table-empty">Cargando anteproyectos...</td></tr>
              <tr v-else-if="topRecentProjects.length === 0"><td colspan="4" class="tecnm-table-empty">No hay anteproyectos registrados para la selección.</td></tr>
              <tr v-for="p in topRecentProjects" v-else :key="p.id">
                <td>
                  <router-link to="/projects/review" class="tecnm-table-link">{{ p.title }}</router-link>
                  <div v-if="p.companyName" class="tecnm-text-sub">{{ p.companyName }}</div>
                </td>
                <td>
                  <strong>{{ p.studentName || 'Estudiante' }}</strong>
                  <div class="tecnm-text-sub">{{ p.careerName || (careersMap[p.careerId] || '') }}</div>
                </td>
                <td>{{ formatTecNMDate(p.createdAt) }}</td>
                <td><TecnmBadge :status="p.status" /></td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>

    <div v-if="filteredPendingProjects.length > 0" class="tecnm-card" style="margin-top: 1.5rem;">
      <div class="tecnm-card-header">
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon tecnm-header-icon--gold" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M12 6v6h4.5m4.5 0a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
          </svg>
          <h3 class="tecnm-card-title">Anteproyectos Pendientes de Dictamen</h3>
        </div>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <router-link to="/projects/review" class="tecnm-link-action">Ver todos ({{ filteredPendingProjects.length }}) &rarr;</router-link>
          <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.adminPending ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'adminPending')">
            <span>{{ collapsedTables.adminPending ? 'Mostrar' : 'Ocultar' }}</span>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.adminPending ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
              <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
            </svg>
          </button>
        </div>
      </div>
      <div v-show="!collapsedTables.adminPending" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Título y Empresa</th>
                <th>Estudiante</th>
                <th>Fecha Registro</th>
                <th style="text-align: right;">Acción</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="p in topPendingProjects" :key="p.id">
                <td>
                  <strong>{{ p.title }}</strong>
                  <div class="tecnm-text-sub">{{ p.companyName || 'Empresa Receptora' }}</div>
                </td>
                <td>{{ p.studentName || 'Estudiante' }}</td>
                <td>{{ formatTecNMDate(p.createdAt) }}</td>
                <td style="text-align: right;">
                  <router-link to="/projects/review" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm">Revisar</router-link>
                </td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>
  </template>

  <!-- VISTA JEFE DE CARRERA -->
  <template v-else-if="isCareerHead">
    <div v-if="activeCareerHeadTab === 'jefatura'">
      <div v-if="unassignedStudents.length > 0" class="tecnm-card" style="margin-bottom: 1.5rem;">
        <div class="tecnm-card-header" style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem;">
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon tecnm-header-icon--gold" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m9-.75a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9 3.75h.008v.008H12v-.008Z" />
            </svg>
            <h3 class="tecnm-card-title">Residentes Pendientes de Asignación</h3>
            <span class="tecnm-badge tecnm-badge-warning" style="font-size: 0.75rem;">{{ unassignedStudents.length }} por asignar</span>
          </div>
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <router-link to="/advisors/assignments" class="tecnm-link-action">Asignar Asesores &rarr;</router-link>
            <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.careerUnassigned ? 'Expandir lista' : 'Colapsar lista'" @click="emit('toggle-collapse', 'careerUnassigned')">
              <span>{{ collapsedTables.careerUnassigned ? 'Mostrar' : 'Ocultar' }}</span>
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.careerUnassigned ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
                <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
              </svg>
            </button>
          </div>
        </div>
        <div v-show="!collapsedTables.careerUnassigned" class="tecnm-card-body tecnm-p-0">
          <ul class="list-panel">
            <li v-for="stu in recentUnassignedStudents" :key="stu.id" class="list-panel-item" style="display: flex; justify-content: space-between; align-items: center; padding: 0.875rem 1.25rem; border-bottom: 1px solid var(--tecnm-border-color); gap: 1rem;">
              <div style="display: flex; align-items: center; gap: 0.875rem; min-width: 0;">
                <div style="width: 36px; height: 36px; border-radius: 50%; background: var(--color-warning-badge); color: var(--color-warning-text); display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 0.85rem; flex-shrink: 0;">
                  {{ (stu.fullName || stu.firstName || 'E').charAt(0).toUpperCase() }}
                </div>
                <div style="min-width: 0;">
                  <strong style="color: var(--tecnm-text-primary); font-size: 0.9rem; display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
                    {{ stu.fullName || `${stu.firstName} ${stu.lastName}` }}
                  </strong>
                  <div class="tecnm-text-sub" style="font-size: 0.775rem;">No. Control: <strong>{{ stu.controlNumber }}</strong></div>
                </div>
              </div>
              <router-link to="/advisors/assignments" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" style="flex-shrink: 0;">Asignar &rarr;</router-link>
            </li>
          </ul>
          <div v-if="unassignedStudents.length > 3" style="padding: 0.625rem 1.25rem; background: var(--color-gray-50); border-top: 1px solid var(--tecnm-border-color); text-align: right;">
            <router-link to="/advisors/assignments" style="font-size: 0.8rem; font-weight: 600; color: var(--tecnm-blue-primary);">
              Ver los {{ unassignedStudents.length - 3 }} pendientes restantes en Asignación &rarr;
            </router-link>
          </div>
        </div>
      </div>

      <div class="tecnm-card">
        <div class="tecnm-card-header" style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.5rem;">
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
            </svg>
            <h3 class="tecnm-card-title">Supervisión de Anteproyectos Recientes</h3>
          </div>
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <router-link to="/projects/review" class="tecnm-link-action">Ver todos ({{ careerHeadActiveProjects.length }}) &rarr;</router-link>
            <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.careerProjects ? 'Expandir lista' : 'Colapsar lista'" @click="emit('toggle-collapse', 'careerProjects')">
              <span>{{ collapsedTables.careerProjects ? 'Mostrar' : 'Ocultar' }}</span>
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.careerProjects ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
                <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
              </svg>
            </button>
          </div>
        </div>
        <div v-show="!collapsedTables.careerProjects" class="tecnm-card-body tecnm-p-0">
          <div v-if="isLoading" style="padding: 2rem; text-align: center; color: var(--tecnm-text-muted);">Cargando anteproyectos...</div>
          <div v-else-if="careerHeadActiveProjects.length === 0" style="padding: 2rem; text-align: center; color: var(--tecnm-text-muted); font-size: 0.875rem;">
            No hay anteproyectos activos registrados actualmente para tu carrera.
          </div>
          <ul v-else class="list-panel">
            <li v-for="p in recentActiveProjects" :key="p.id" class="list-panel-item" style="display: flex; justify-content: space-between; align-items: center; padding: 0.875rem 1.25rem; border-bottom: 1px solid var(--tecnm-border-color); gap: 1rem;">
              <div style="flex: 1; min-width: 0;">
                <div style="display: flex; align-items: center; gap: 0.5rem; margin-bottom: 0.25rem; flex-wrap: wrap;">
                  <strong style="color: var(--tecnm-text-primary); font-size: 0.9rem;">{{ p.title }}</strong>
                  <TecnmBadge :status="p.status" style="flex-shrink: 0;" />
                </div>
                <div class="tecnm-text-sub" style="font-size: 0.8rem; display: flex; gap: 0.875rem; flex-wrap: wrap;">
                  <span>Estudiante: <strong>{{ p.studentName || 'Estudiante' }}</strong> ({{ p.studentControlNumber }})</span>
                  <span v-if="p.companyName">• Empresa: {{ p.companyName }}</span>
                  <span>• Asesor: <strong>{{ p.advisorName || 'Por Asignar' }}</strong></span>
                </div>
              </div>
              <router-link to="/projects/review" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" style="flex-shrink: 0;">Ver Detalle</router-link>
            </li>
          </ul>
        </div>
      </div>
    </div>

    <div v-else>
      <div class="tecnm-card" style="margin-bottom: 1.5rem; border-top: 3px solid var(--tecnm-blue-primary);">
        <div class="tecnm-card-header">
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon tecnm-header-icon--gold" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" d="M4.26 10.147a60.438 60.438 0 0 0-.491 6.347A48.62 48.62 0 0 1 12 20.904a48.62 48.62 0 0 1 8.232-4.41 60.46 60.46 0 0 0-.491-6.347m-15.482 0a50.636 50.636 0 0 0-2.658-.813A59.906 59.906 0 0 1 12 3.493a59.903 59.903 0 0 1 10.399 5.84c-.896.248-1.783.52-2.658.814m-15.482 0A50.717 50.717 0 0 1 12 13.489a50.702 50.702 0 0 1 7.74-3.342M6.75 15a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5Zm0 0v-3.675A55.378 55.378 0 0 1 12 8.443m-7.007 11.55A5.981 5.981 0 0 0 6.75 15.75v-1.5" />
            </svg>
            <div>
              <h3 class="tecnm-card-title">Mis Residentes Asesorados (Rol Asesor Académico)</h3>
              <div class="tecnm-text-sub" style="font-size: 0.78rem;">Alumnos asignados directamente a tu asesoría (de tu carrera o foráneos)</div>
            </div>
          </div>
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
            <span class="tecnm-badge tecnm-badge-primary">{{ advisorProjects.length }} Asignado(s)</span>
            <router-link to="/evaluations" class="tecnm-link-action">Bitácora &rarr;</router-link>
            <router-link to="/evaluations/grading" class="tecnm-link-action">Calificaciones &rarr;</router-link>
            <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.careerAdvisorProjects ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'careerAdvisorProjects')">
              <span>{{ collapsedTables.careerAdvisorProjects ? 'Mostrar' : 'Ocultar' }}</span>
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.careerAdvisorProjects ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
                <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
              </svg>
            </button>
          </div>
        </div>

        <div v-show="!collapsedTables.careerAdvisorProjects" class="tecnm-card-body tecnm-p-0">
          <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
            <table class="tecnm-table tecnm-table-striped">
              <thead>
                <tr>
                  <th>Estudiante</th>
                  <th>Proyecto y Empresa</th>
                  <th>Avance Semanal</th>
                  <th>Estado</th>
                  <th style="text-align: right;">Acciones Directas</th>
                </tr>
              </thead>
              <tbody>
                <tr v-if="isLoading"><td colspan="5" class="tecnm-table-empty">Cargando tus alumnos asesorados...</td></tr>
                <tr v-else-if="advisorProjects.length === 0"><td colspan="5" class="tecnm-table-empty">No tienes alumnos asignados para asesorar actualmente.</td></tr>
                <tr v-for="p in advisorProjects" v-else :key="p.id">
                  <td>
                    <strong>{{ p.studentName || 'Estudiante' }}</strong>
                    <div class="tecnm-text-sub">
                      {{ p.studentControlNumber ? `Ctrl: ${p.studentControlNumber}` : '' }}
                      {{ p.careerId ? `• ${careersMap[p.careerId]}` : '' }}
                      <span v-if="p.careerId && userCareerId && Number(p.careerId) !== Number(userCareerId)" class="tecnm-badge tecnm-badge-secondary" style="margin-left: 0.35rem; font-size: 0.7rem;">
                        Otra Carrera
                      </span>
                    </div>
                  </td>
                  <td>
                    <div class="tecnm-project-title-cell">{{ p.title }}</div>
                    <div class="tecnm-text-sub">{{ p.companyName || 'Empresa Receptora' }}</div>
                  </td>
                  <td style="min-width: 140px;">
                    <div class="tecnm-progress-header">
                      <span>{{ getProjectWeekProgress(p) }}/{{ TOTAL_WEEKS }} sem</span>
                      <span>{{ getProjectWeekPercent(p) }}%</span>
                    </div>
                    <div class="tecnm-progress-track">
                      <div class="tecnm-progress-fill" :style="{ width: `${getProjectWeekPercent(p)}%` }"></div>
                    </div>
                  </td>
                  <td><TecnmBadge :status="p.status" /></td>
                  <td style="text-align: right;">
                    <div style="display: flex; gap: 0.5rem; justify-content: flex-end;">
                      <router-link to="/evaluations" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" title="Registrar o revisar bitácora de asesorías">Bitácora</router-link>
                      <router-link to="/evaluations/grading" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" title="Calificar parcial o final">Evaluar</router-link>
                    </div>
                  </td>
                </tr>
              </tbody>
            </table>
          </UiTable>
        </div>
      </div>
    </div>
  </template>

  <!-- VISTA JEFE DE DIVISIÓN -->
  <template v-else-if="isDepartmentHeadOrAcademic">
    <div class="tecnm-card">
      <div class="tecnm-card-header">
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon tecnm-header-icon--gold" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M9 12h3.75M9 15h3.75M9 18h3.75m3 .75H18a2.25 2.25 0 0 0 2.25-2.25V6.108c0-1.135-.845-2.098-1.976-2.192a48.424 48.424 0 0 0-1.123-.08m-5.801 0c-.065.21-.1.433-.1.664 0 .414.336.75.75.75h4.5a.75.75 0 0 0 .75-.75 2.25 2.25 0 0 0-.1-.664m-5.8 0A2.251 2.251 0 0 1 13.5 2.25H15c1.012 0 1.867.668 2.15 1.586m-5.8 0c-.376.023-.75.05-1.124.08C9.095 4.01 8.25 4.973 8.25 6.108V8.25m0 0H4.875c-.621 0-1.125.504-1.125 1.125v11.25c0 .621.504 1.125 1.125 1.125h9.75c.621 0 1.125-.504 1.125-1.125V9.375c0-.621-.504-1.125-1.125-1.125H8.25ZM6.75 12h.008v.008H6.75V12Zm0 3h.008v.008H6.75V15Zm0 3h.008v.008H6.75V18Z" />
          </svg>
          <h3 class="tecnm-card-title">Bandeja de Dictamen de Anteproyectos</h3>
        </div>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <router-link to="/projects/review" class="tecnm-link-action">Ver todos los pendientes ({{ filteredPendingProjects.length }}) &rarr;</router-link>
          <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.deptPending ? 'Expandir bandeja' : 'Colapsar bandeja'" @click="emit('toggle-collapse', 'deptPending')">
            <span>{{ collapsedTables.deptPending ? 'Mostrar' : 'Ocultar' }}</span>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.deptPending ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
              <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
            </svg>
          </button>
        </div>
      </div>
      <div v-show="!collapsedTables.deptPending" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Título y Empresa</th>
                <th>Estudiante</th>
                <th>Fecha Envío</th>
                <th>Estado</th>
                <th style="text-align: right;">Acción</th>
              </tr>
            </thead>
            <tbody>
              <tr v-if="isLoading"><td colspan="5" class="tecnm-table-empty">Cargando solicitudes de dictamen...</td></tr>
              <tr v-else-if="topPendingProjects.length === 0"><td colspan="5" class="tecnm-table-empty">No hay anteproyectos pendientes de dictamen en este momento.</td></tr>
              <tr v-for="p in topPendingProjects" v-else :key="p.id">
                <td>
                  <strong>{{ p.title }}</strong>
                  <div class="tecnm-text-sub">{{ p.companyName || 'Empresa Receptora' }}</div>
                </td>
                <td>
                  <strong>{{ p.studentName || 'Estudiante' }}</strong>
                  <div class="tecnm-text-sub">{{ p.studentControlNumber ? `Ctrl: ${p.studentControlNumber}` : '' }}</div>
                </td>
                <td>{{ formatTecNMDate(p.createdAt) }}</td>
                <td><TecnmBadge :status="p.status" /></td>
                <td style="text-align: right;">
                  <router-link to="/projects/review" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm">Dictaminar</router-link>
                </td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>

    <div class="tecnm-card" style="margin-top: 1.5rem;">
      <div class="tecnm-card-header">
        <h3 class="tecnm-card-title">Anteproyectos en Seguimiento</h3>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <router-link to="/projects/review" class="tecnm-link-action">Ver todos &rarr;</router-link>
          <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.deptRecent ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'deptRecent')">
            <span>{{ collapsedTables.deptRecent ? 'Mostrar' : 'Ocultar' }}</span>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.deptRecent ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
              <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
            </svg>
          </button>
        </div>
      </div>
      <div v-show="!collapsedTables.deptRecent" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Título</th>
                <th>Estudiante</th>
                <th>Asesor Asignado</th>
                <th>Estado</th>
              </tr>
            </thead>
            <tbody>
              <tr v-if="topRecentProjects.length === 0"><td colspan="4" class="tecnm-table-empty">No hay registros recientes.</td></tr>
              <tr v-for="p in topRecentProjects" v-else :key="p.id">
                <td>{{ p.title }}</td>
                <td>{{ p.studentName || 'Estudiante' }}</td>
                <td>{{ p.advisorName || 'Sin asignar' }}</td>
                <td><TecnmBadge :status="p.status" /></td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>
  </template>

  <!-- VISTA VINCULACIÓN -->
  <template v-else-if="currentRole === 'vinculacion'">
    <div class="tecnm-card">
      <div class="tecnm-card-header">
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 21h16.5M4.5 3h15M5.25 3v18m13.5-18v18M9 6.75h1.5m-1.5 3h1.5m-1.5 3h1.5m3-6H15m-1.5 3H15m-1.5 3H15M9 21v-3.375c0-.621.504-1.125 1.125-1.125h3.75c.621 0 1.125.504 1.125 1.125V21" />
          </svg>
          <h3 class="tecnm-card-title">Empresas Receptoras Vinculadas</h3>
        </div>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <router-link to="/companies" class="tecnm-link-action">Gestionar Empresas &rarr;</router-link>
          <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.vinculacionCompanies ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'vinculacionCompanies')">
            <span>{{ collapsedTables.vinculacionCompanies ? 'Mostrar' : 'Ocultar' }}</span>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.vinculacionCompanies ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
              <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
            </svg>
          </button>
        </div>
      </div>
      <div v-show="!collapsedTables.vinculacionCompanies" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Razón Social</th>
                <th>Sector / Giro</th>
                <th>Contacto</th>
                <th>Convenio</th>
              </tr>
            </thead>
            <tbody>
              <tr v-if="isLoading"><td colspan="4" class="tecnm-table-empty">Cargando empresas receptoras...</td></tr>
              <tr v-else-if="topCompanies.length === 0"><td colspan="4" class="tecnm-table-empty">No hay empresas registradas actualmente.</td></tr>
              <tr v-for="c in topCompanies" v-else :key="c.id">
                <td>
                  <strong>{{ c.name }}</strong>
                  <div class="tecnm-text-sub">{{ c.city ? `${c.city}, ${c.state || ''}` : '' }}</div>
                </td>
                <td>{{ c.sector || 'General' }}</td>
                <td>{{ c.contactEmail || c.contactPhone || '—' }}</td>
                <td>
                  <span :class="c.hasAgreement ? 'tecnm-badge tecnm-badge-success' : 'tecnm-badge tecnm-badge-neutral'">
                    {{ c.hasAgreement ? 'Vigente' : 'En Trámite' }}
                  </span>
                </td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>

    <div class="tecnm-card" style="margin-top: 1.5rem;">
      <div class="tecnm-card-header">
        <h3 class="tecnm-card-title">Proyectos Listos para Carta de Presentación</h3>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <router-link to="/projects/review" class="tecnm-link-action">Ver todos &rarr;</router-link>
          <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.vinculacionReady ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'vinculacionReady')">
            <span>{{ collapsedTables.vinculacionReady ? 'Mostrar' : 'Ocultar' }}</span>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.vinculacionReady ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
              <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
            </svg>
          </button>
        </div>
      </div>
      <div v-show="!collapsedTables.vinculacionReady" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Estudiante</th>
                <th>Proyecto</th>
                <th>Empresa</th>
                <th style="text-align: right;">Acción</th>
              </tr>
            </thead>
            <tbody>
              <tr v-if="topRecentProjects.length === 0"><td colspan="4" class="tecnm-table-empty">No hay proyectos en esta categoría.</td></tr>
              <tr v-for="p in topRecentProjects" v-else :key="p.id">
                <td>
                  <strong>{{ p.studentName }}</strong>
                  <div class="tecnm-text-sub">{{ p.studentControlNumber }}</div>
                </td>
                <td>{{ p.title }}</td>
                <td>{{ p.companyName || 'Empresa' }}</td>
                <td style="text-align: right;">
                  <router-link to="/students" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm">Expediente</router-link>
                </td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>
  </template>

  <!-- VISTA DIRECTOR / COORDINADORA -->
  <template v-else-if="isDirectorOrCoordinator">
    <div class="tecnm-card">
      <div class="tecnm-card-header">
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
          <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
            <path stroke-linecap="round" stroke-linejoin="round" d="M3 13.125C3 12.504 3.504 12 4.125 12h2.25c.621 0 1.125.504 1.125 1.125v6.75C7.5 20.496 6.996 21 6.375 21h-2.25A1.125 1.125 0 0 1 3 19.875v-6.75ZM9.75 8.625c0-.621.504-1.125 1.125-1.125h2.25c.621 0 1.125.504 1.125 1.125v11.25c0 .621-.504 1.125-1.125 1.125h-2.25a1.125 1.125 0 0 1-1.125-1.125V8.625ZM16.5 4.125c0-.621.504-1.125 1.125-1.125h2.25C20.496 3 21 3.504 21 4.125v15.75c0 .621-.504 1.125-1.125 1.125h-2.25a1.125 1.125 0 0 1-1.125-1.125V4.125Z" />
          </svg>
          <h3 class="tecnm-card-title">Distribución Institucional por Carrera</h3>
        </div>
        <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.directorDistribution ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'directorDistribution')">
          <span>{{ collapsedTables.directorDistribution ? 'Mostrar' : 'Ocultar' }}</span>
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.directorDistribution ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
            <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
          </svg>
        </button>
      </div>
      <div v-show="!collapsedTables.directorDistribution" class="tecnm-card-body tecnm-p-0">
        <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
          <table class="tecnm-table">
            <thead>
              <tr>
                <th>Programa Educativo</th>
                <th>Residentes Activos</th>
                <th>Concluidos</th>
                <th>Estado</th>
              </tr>
            </thead>
            <tbody>
              <tr>
                <td><strong>Ing. en Energías Renovables</strong></td>
                <td>{{ Math.round((adminMetrics.totalStudents || 0) * 0.35) }}</td>
                <td>{{ Math.round((adminMetrics.completedResidencies || 0) * 0.4) }}</td>
                <td><span class="tecnm-badge tecnm-badge-success">Operando</span></td>
              </tr>
              <tr>
                <td><strong>Ing. Industrial</strong></td>
                <td>{{ Math.round((adminMetrics.totalStudents || 0) * 0.30) }}</td>
                <td>{{ Math.round((adminMetrics.completedResidencies || 0) * 0.3) }}</td>
                <td><span class="tecnm-badge tecnm-badge-success">Operando</span></td>
              </tr>
              <tr>
                <td><strong>Ing. Mecatrónica</strong></td>
                <td>{{ Math.round((adminMetrics.totalStudents || 0) * 0.20) }}</td>
                <td>{{ Math.round((adminMetrics.completedResidencies || 0) * 0.2) }}</td>
                <td><span class="tecnm-badge tecnm-badge-success">Operando</span></td>
              </tr>
              <tr>
                <td><strong>Ing. Informática</strong></td>
                <td>{{ Math.round((adminMetrics.totalStudents || 0) * 0.15) }}</td>
                <td>{{ Math.round((adminMetrics.completedResidencies || 0) * 0.1) }}</td>
                <td><span class="tecnm-badge tecnm-badge-success">Operando</span></td>
              </tr>
            </tbody>
          </table>
        </UiTable>
      </div>
    </div>
  </template>

  <!-- VISTA ASESOR -->
  <div v-else-if="currentRole === 'advisor'" class="tecnm-card">
    <div class="tecnm-card-header">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M18 18.72a9.094 9.094 0 0 0 3.741-.479 3 3 0 0 0-4.682-2.72m.94 3.198.001.031c0 .225-.012.447-.037.666A11.944 11.944 0 0 1 12 21c-2.17 0-4.207-.576-5.963-1.584A6.062 6.062 0 0 1 6 18.719m12 0a5.971 5.971 0 0 0-.941-3.197m0 0A5.995 5.995 0 0 0 12 12.75a5.995 5.995 0 0 0-5.058 2.772m0 0a3 3 0 0 0-4.681 2.72 8.986 8.986 0 0 0 3.74.477m.94-3.197a5.971 5.971 0 0 0-.94 3.197M15 6.75a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z" />
        </svg>
        <h3 class="tecnm-card-title">Mis Residentes Asignados</h3>
      </div>
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <router-link to="/evaluations" class="tecnm-link-action">Ver todos ({{ advisorProjects.length }}) &rarr;</router-link>
        <button type="button" class="tecnm-btn tecnm-btn-ghost tecnm-btn-sm" style="padding: 0.2rem 0.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem;" :title="collapsedTables.advisorProjects ? 'Expandir tabla' : 'Colapsar tabla'" @click="emit('toggle-collapse', 'advisorProjects')">
          <span>{{ collapsedTables.advisorProjects ? 'Mostrar' : 'Ocultar' }}</span>
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" :style="{ transform: collapsedTables.advisorProjects ? 'rotate(0deg)' : 'rotate(180deg)', transition: 'transform 0.2s ease' }">
            <path stroke-linecap="round" stroke-linejoin="round" d="m19.5 8.25-7.5 7.5-7.5-7.5" />
          </svg>
        </button>
      </div>
    </div>

    <div v-show="!collapsedTables.advisorProjects" class="tecnm-card-body tecnm-p-0">
      <UiTable label="Indicadores del panel" class="tecnm-table-responsive">
        <table class="tecnm-table tecnm-table-striped">
          <thead>
            <tr>
              <th>Estudiante</th>
              <th>Proyecto y Empresa</th>
              <th>Avance Semanal</th>
              <th>Estado</th>
              <th style="text-align: right;">Acciones Directas</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="isLoading"><td colspan="5" class="tecnm-table-empty">Cargando residentes a tu cargo...</td></tr>
            <tr v-else-if="topAdvisorProjects.length === 0"><td colspan="5" class="tecnm-table-empty">Actualmente no tienes residentes asignados por la Jefatura de División.</td></tr>
            <tr v-for="p in topAdvisorProjects" v-else :key="p.id">
              <td>
                <strong>{{ p.studentName || 'Estudiante' }}</strong>
                <div class="tecnm-text-sub">
                  {{ p.studentControlNumber ? `Ctrl: ${p.studentControlNumber}` : '' }}
                  {{ p.careerId ? `• ${careersMap[p.careerId]}` : '' }}
                </div>
              </td>
              <td>
                <div class="tecnm-project-title-cell">{{ p.title }}</div>
                <div class="tecnm-text-sub">{{ p.companyName || 'Empresa Receptora' }}</div>
              </td>
              <td style="min-width: 140px;">
                <div class="tecnm-progress-header">
                  <span>{{ getProjectWeekProgress(p) }}/{{ TOTAL_WEEKS }} sem</span>
                  <span>{{ getProjectWeekPercent(p) }}%</span>
                </div>
                <div class="tecnm-progress-track">
                  <div class="tecnm-progress-fill" :style="{ width: `${getProjectWeekPercent(p)}%` }"></div>
                </div>
              </td>
              <td><TecnmBadge :status="p.status" /></td>
              <td style="text-align: right;">
                <div class="tecnm-row-actions">
                  <router-link to="/evaluations" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" title="Bitácora de Asesorías">Bitácora</router-link>
                  <router-link to="/activities/schedule" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm" title="Cronograma de Actividades">Cronograma</router-link>
                  <router-link to="/evaluations/grading" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" title="Evaluar Parciales / Final">Evaluar</router-link>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </UiTable>
    </div>
  </div>
</template>
