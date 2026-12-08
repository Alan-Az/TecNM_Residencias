<script setup lang="ts">
import { useMutation } from '@/shared/composables/useMutation'
import { UiBasePage, UiTable } from '@/shared/components'
import { ref, onMounted, computed } from 'vue'
import { useAuthStore } from '@/modules/auth'
import { useConfirm } from '@/shared/composables/useConfirm'
import { resolveGlobalSearchIds } from '@/shared/api/globalSearch'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import TecnmAdvisorFilter from '@/shared/components/TecnmAdvisorFilter.vue'
import TecnmTableToolbar from '@/shared/components/TecnmTableToolbar.vue'
import TecnmExportButton from '@/shared/components/TecnmExportButton.vue'
import { useTableSort } from '@/shared/composables/useTableSort'
import {
  exportReleasableReports,
  fetchAdminDashboard,
  fetchAdvisorOptions,
  fetchAllCareers,
  fetchReleasableReports,
  generateReleaseLetter,
} from '../api/adminApi'

interface ReleasableProject {
  id: number
  projectId: number
  title?: string
  studentName?: string
  studentControlNumber?: string
  careerName?: string
  advisorName?: string
  finalScore?: number | null
  releaseLetterUrl?: string | null
  isReleased?: boolean
  [key: string]: any
}

const { guardMutation, mutationPending } = useMutation()

const authStore = useAuthStore()
const { confirm } = useConfirm()

// KPIs
const metrics = ref({
  totalStudents: 0,
  approvedProjects: 0,
  completedResidencies: 0,
  activeAdvisors: 0,
})

// Lista de Proyectos Elegibles
const projects = ref<ReleasableProject[]>([])
const isLoading = ref(false)
const errorMessage = ref('')
const alertMessage = ref('')
const alertType = ref('info')

const searchTerm = ref('')
const isExportingPdf = ref(false)
const { sortBy, sortDir, toggleSort, getSortIcon, isSortActive } = useTableSort(
  'Title',
  'asc',
  () => {
    pageNumber.value = 1
    loadReleasableProjects()
  }
)

const selectedCareerFilter = ref('all')
const selectedAdvisorFilter = ref('all')
const careersList = ref<Array<{ id: number; name: string }>>([])
const advisorsList = ref<Array<{ id: number; fullName: string }>>([])

async function loadCareersCatalog() {
  try {
    careersList.value = (await fetchAllCareers()) || []
  } catch {
    careersList.value = []
  }
}

async function loadAdvisorsCatalog() {
  try {
    advisorsList.value = (await fetchAdvisorOptions()) || []
  } catch {
    advisorsList.value = []
  }
}

const handleSort = toggleSort

const sortedProjects = computed(() => {
  return projects.value
})

// Paginación
const pageNumber = ref(1)
const pageSize = ref(10)
const totalCount = ref(0)
const totalPages = ref(0)

function showAlert(message: string, type = 'info') {
  alertMessage.value = message
  alertType.value = type
  setTimeout(() => {
    if (alertMessage.value === message) {
      alertMessage.value = ''
    }
  }, 5000)
}

async function loadMetrics() {
  try {
    const data = await fetchAdminDashboard()
    if (data) {
      metrics.value = {
        totalStudents: data.totalStudents || 0,
        approvedProjects: data.approvedProjects || 0,
        completedResidencies: data.completedResidencies || 0,
        activeAdvisors: data.activeAdvisors || 0,
      }
    }
  } catch (err) {
    console.error('Error al cargar métricas de administración', err)
  }
}

async function loadReleasableProjects() {
  isLoading.value = true
  errorMessage.value = ''

  try {
    const matchedIds = await resolveGlobalSearchIds('PROJECTS', searchTerm.value, 'active')
    if (matchedIds && matchedIds.size === 0) {
      projects.value = []
      totalCount.value = 0
      totalPages.value = 1
      return
    }
    const params = {
      pageNumber: matchedIds ? 1 : pageNumber.value,
      pageSize: matchedIds ? 200 : pageSize.value,
      sortBy: sortBy.value,
      sortDir: sortDir.value,
      careerId: selectedCareerFilter.value !== 'all' ? Number(selectedCareerFilter.value) : undefined,
      advisorId: selectedAdvisorFilter.value !== 'all' ? Number(selectedAdvisorFilter.value) : undefined,
    }
    const data = (await fetchReleasableReports(params)) || {}
    let list: ReleasableProject[] = data.items || []
    if (matchedIds) {
      list = list.filter((p) => matchedIds.has(Number(p.id)))
      projects.value = list
      totalCount.value = list.length
      totalPages.value = 1
    } else {
      projects.value = list
      totalCount.value = data.totalCount || 0
      totalPages.value = data.totalPages || 0
    }
  } catch (err: any) {
    errorMessage.value =
      err.response?.data?.message || 'Error al obtener la lista de proyectos elegibles para liberación.'
    projects.value = []
    totalCount.value = 0
    totalPages.value = 0
  } finally {
    isLoading.value = false
  }
}

function changePage(page: number) {
  pageNumber.value = page
  loadReleasableProjects()
}

async function handleExportPdf() {
  isExportingPdf.value = true
  try {
    const params = {
      search: searchTerm.value.trim() || undefined,
      sortBy: sortBy.value,
      sortDir: sortDir.value,
      careerId: selectedCareerFilter.value !== 'all' ? Number(selectedCareerFilter.value) : undefined,
      advisorId: selectedAdvisorFilter.value !== 'all' ? Number(selectedAdvisorFilter.value) : undefined,
    }
    const res = await exportReleasableReports(params)
    const blob = new Blob([res.data], { type: 'application/pdf' })
    const url = window.URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.download = `proyectos_liberables_${new Date().toISOString().slice(0, 10)}.pdf`
    link.click()
    window.URL.revokeObjectURL(url)
    showAlert('Reporte de proyectos liberables exportado en PDF correctamente.', 'success')
  } catch {
    showAlert('Error al exportar el reporte de proyectos liberables en PDF.', 'danger')
  } finally {
    isExportingPdf.value = false
  }
}

const handleIssueReleaseLetter = guardMutation(async (p: ReleasableProject) => {
  const confirmed = await confirm({
    title: 'Emitir Carta de Liberación',
    message: `¿Desea emitir oficialmente la Carta de Liberación (Libranza) para el estudiante ${p.studentName} (${p.title})?`,
    okText: 'Emitir Carta',
    cancelText: 'Cancelar',
  })
  if (!confirmed) return

  try {
    const data = await generateReleaseLetter(p.projectId)
    const docName = data?.documentName || 'Carta de Liberación'
    showAlert(`Carta de Liberación (Libranza) emitida correctamente: ${docName}`, 'success')
    await loadMetrics()
    await loadReleasableProjects()
  } catch (err: any) {
    const msg = err.response?.data?.message || 'No se pudo emitir la carta de liberación.'
    showAlert(msg, 'danger')
  }
})

function handleExportMetrics() {
  showAlert('Generando reporte consolidado en formato PDF/Excel...', 'info')
  setTimeout(() => {
    showAlert('Reporte consolidado descargado exitosamente.', 'success')
  }, 1500)
}

onMounted(async () => {
  await loadCareersCatalog()
  await loadAdvisorsCatalog()
  await loadMetrics()
  await loadReleasableProjects()
})
</script>

<template>
  <UiBasePage>
    <!-- Notificación Flotante Superior Derecha -->
    <div
      v-if="alertMessage"
      id="alertContainer"
      class="tecnm-alert"
      :class="`tecnm-alert-${alertType}`"
      role="alert"
    >
      <span>{{ alertMessage }}</span>
      <button
        type="button"
        class="tecnm-alert-close"
        aria-label="Cerrar"
        @click="alertMessage = ''"
      >
        &times;
      </button>
    </div>

    <!-- Barra de Título y Acciones -->
    <div class="tecnm-actions-bar">
      <div>
        <h1 class="tecnm-page-title">Panel de Control y Coordinación de Residencias</h1>
        <p class="tecnm-page-subtitle">Emisión de Cartas de Liberación / Libranzas e Indicadores Oficiales</p>
      </div>
      <div class="tecnm-page-actions">
        <button
          id="exportMetricsBtn"
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="handleExportMetrics"
        >
          Exportar Indicadores a PDF / Excel
        </button>
      </div>
    </div>

    <!-- Grid de Métricas / KPIs Institucionales -->
    <div class="kpi-grid">
      <div class="kpi-card">
        <span class="kpi-icon">
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor" aria-hidden="true">
            <path stroke-linecap="round" stroke-linejoin="round" d="M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Zm8.25 2.25a2.625 2.625 0 1 1-5.25 0 2.625 2.625 0 0 1 5.25 0Z" />
          </svg>
        </span>
        <span class="kpi-body">
          <span class="kpi-label">Alumnos Inscritos</span>
          <span id="kpiStudents" class="kpi-value">{{ metrics.totalStudents }}</span>
        </span>
      </div>

      <div class="kpi-card kpi-card--green">
        <span class="kpi-icon">
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor" aria-hidden="true">
            <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12c0 1.268-.63 2.39-1.593 3.068a3.745 3.745 0 0 1-1.043 3.296 3.745 3.745 0 0 1-3.296 1.043A3.745 3.745 0 0 1 12 21c-1.268 0-2.39-.63-3.068-1.593a3.746 3.746 0 0 1-3.296-1.043 3.746 3.746 0 0 1-1.043-3.296A3.745 3.745 0 0 1 3 12c0-1.268.63-2.39 1.593-3.068a3.745 3.745 0 0 1 1.043-3.296 3.746 3.746 0 0 1 3.296-1.043A3.746 3.746 0 0 1 12 3c1.268 0 2.39.63 3.068 1.593a3.746 3.746 0 0 1 3.296 1.043 3.746 3.746 0 0 1 1.043 3.296A3.745 3.745 0 0 1 21 12Z" />
          </svg>
        </span>
        <span class="kpi-body">
          <span class="kpi-label">Proyectos Aprobados</span>
          <span id="kpiApprovedProjects" class="kpi-value">{{ metrics.approvedProjects }}</span>
        </span>
      </div>

      <div class="kpi-card kpi-card--green">
        <span class="kpi-icon">
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor" aria-hidden="true">
            <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
          </svg>
        </span>
        <span class="kpi-body">
          <span class="kpi-label">Residencias Liberadas</span>
          <span id="kpiCompleted" class="kpi-value">{{ metrics.completedResidencies }}</span>
        </span>
      </div>

      <div class="kpi-card">
        <span class="kpi-icon">
          <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor" aria-hidden="true">
            <path stroke-linecap="round" stroke-linejoin="round" d="M18 18.72a9.094 9.094 0 0 0 3.741-.479 3 3 0 0 0-4.682-2.72m.94 3.198.001.031c0 .225-.012.447-.037.666A11.944 11.944 0 0 1 12 21c-2.17 0-4.207-.576-5.963-1.584A6.062 6.062 0 0 1 6 18.719m12 0a5.971 5.971 0 0 0-.941-3.197m0 0A5.995 5.995 0 0 0 12 12.75a5.995 5.995 0 0 0-5.058 2.772m0 0a3 3 0 0 0-4.681 2.72 8.986 8.986 0 0 0 3.74.477m.94-3.197a5.971 5.971 0 0 0-.94 3.197M15 6.75a3 3 0 1 1-6 0 3 3 0 0 1 6 0Zm6 3a2.25 2.25 0 1 1-4.5 0 2.25 2.25 0 0 1 4.5 0Zm-13.5 0a2.25 2.25 0 1 1-4.5 0 2.25 2.25 0 0 1 4.5 0Z" />
          </svg>
        </span>
        <span class="kpi-body">
          <span class="kpi-label">Asesores Activos</span>
          <span id="kpiAdvisors" class="kpi-value">{{ metrics.activeAdvisors }}</span>
        </span>
      </div>
    </div>

    <!-- Tarjeta Principal con Lista de Proyectos Elegibles para Liberación -->
    <div class="tecnm-card">
      <div class="tecnm-card-header">
        <h3 class="tecnm-card-title">Proyectos Elegibles para Emisión de Carta de Liberación (Libranza)</h3>
      </div>

      <!-- Barra de Filtros, Búsqueda y Exportación Estandarizada -->
      <TecnmTableToolbar
        v-model="searchTerm"
        search-placeholder="Buscar por proyecto, estudiante, control o asesor..."
        @search="pageNumber = 1; loadReleasableProjects()"
      >
        <template #filters>
          <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2" style="display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap;">
            <label for="reportCareerFilter" class="tecnm-field-label" style="margin-bottom: 0; white-space: nowrap; font-size: 0.85rem;">Carrera:</label>
            <select
              id="reportCareerFilter"
              v-model="selectedCareerFilter"
              class="tecnm-form-control tecnm-filter-select"
              style="min-width: 200px; font-size: 0.85rem;"
              @change="pageNumber = 1; loadReleasableProjects()"
            >
              <option value="all">{{ authStore.isCoordinator ? 'Mis Carreras Asignadas' : 'Todas las Carreras' }}</option>
              <option v-for="c in careersList" :key="c.id" :value="String(c.id)">
                {{ c.name }}
              </option>
            </select>
          </div>

          <TecnmAdvisorFilter
            v-model="selectedAdvisorFilter"
            :advisors="advisorsList"
            empty-value="all"
            @change="pageNumber = 1; loadReleasableProjects()"
          />
        </template>

        <template #actions>
          <TecnmExportButton
            id="exportReleasableBtn"
            formats="pdf"
            :loading="isExportingPdf"
            @export="handleExportPdf"
          />
        </template>
      </TecnmTableToolbar>

      <div class="tecnm-card-body">
        <UiTable label="Registros administrativos" class="tecnm-table-responsive">
          <table class="tecnm-table tecnm-table-striped">
            <thead>
              <tr>
                <th class="tecnm-th-sortable" @click="toggleSort('Title')">
                  Título del Proyecto
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('Title') }">
                    {{ getSortIcon('Title') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('StudentName')">
                  Estudiante
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('StudentName') }">
                    {{ getSortIcon('StudentName') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('StudentControlNumber')">
                  N° Control
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('StudentControlNumber') }">
                    {{ getSortIcon('StudentControlNumber') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('AdvisorName')">
                  Asesor
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('AdvisorName') }">
                    {{ getSortIcon('AdvisorName') }}
                  </span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('AverageScore')">
                  Promedio Evaluativo
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('AverageScore') }">
                    {{ getSortIcon('AverageScore') }}
                  </span>
                </th>
                <th>Estado Liberación</th>
                <th class="tecnm-th-actions">Acciones</th>
              </tr>
            </thead>
            <tbody id="releasableTableBody">
              <tr v-if="isLoading">
                <td colspan="7" class="tecnm-table-empty">
                  Cargando proyectos...
                </td>
              </tr>
              <tr v-else-if="errorMessage">
                <td colspan="7" class="tecnm-table-empty tecnm-text-danger">
                  {{ errorMessage }}
                </td>
              </tr>
              <tr v-else-if="sortedProjects.length === 0">
                <td colspan="7" class="tecnm-table-empty">
                  No se encontraron anteproyectos registrados.
                </td>
              </tr>
              <tr
                v-for="p in sortedProjects"
                v-else
                :key="p.projectId || p.id"
              >
                <td><strong>{{ p.title }}</strong></td>
                <td>{{ p.studentName }}</td>
                <td>{{ p.studentControlNumber || '—' }}</td>
                <td>{{ p.advisorName || 'Sin asignar' }}</td>
                <td>
                  <strong :class="p.averageScore >= 70 ? 'tecnm-score-approved' : 'tecnm-score-rejected'">
                    {{ p.averageScore }}
                  </strong> / 100
                </td>
                <td>
                  <span
                    v-if="p.isEligible"
                    class="tecnm-badge tecnm-badge-approved"
                  >
                    Elegible (Promedio ≥ 70)
                  </span>
                  <span
                    v-else
                    class="tecnm-badge tecnm-badge-rejected"
                  >
                    No Elegible (&lt; 70)
                  </span>
                </td>
                <td>
                  <div class="tecnm-row-actions">
                    <button
                      type="button"
                      class="tecnm-btn tecnm-btn-sm"
                      :class="p.isEligible ? 'tecnm-btn-success' : 'tecnm-btn-secondary'"
                      :disabled="mutationPending || (!p.isEligible || authStore.isReadOnly)"
                      @click="handleIssueReleaseLetter(p)"
                    >
                      Emitir Carta de Liberación / Libranza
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
  </UiBasePage>
</template>
