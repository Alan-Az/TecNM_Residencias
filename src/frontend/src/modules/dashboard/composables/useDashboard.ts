import { ref, onMounted, computed, watch } from 'vue'
import { useAuthStore } from '@/modules/auth'
import {
  fetchAllCareers,
  fetchPendingAcceptanceDocuments,
  fetchAdminDashboardStats,
  fetchDashboardProjects,
  fetchDashboardCompanies,
  fetchDashboardAdvisors,
  fetchDashboardStudents,
  fetchAdvisorProjects,
  fetchCurrentStudentMe,
  fetchMyProjects,
  fetchMyDocumentDeadlines,
  fetchProjectDocuments,
  fetchProjectActivities,
  fetchCurrentAdvisorMe,
} from '@/modules/dashboard/api/dashboardApi'

export const TOTAL_WEEKS = 16

const STATUS_LABELS: Record<string, string> = {
  draft: 'Borrador',
  pending: 'En Dictamen',
  under_review: 'En Dictamen',
  proposed: 'En Dictamen',
  approved: 'Aprobado',
  in_progress: 'En Progreso',
  completed: 'Completado',
  rejected: 'Correcciones',
  cancelled: 'Cancelado',
}

export function isDeadlinePassed(iso?: string | null): boolean {
  if (!iso) return false
  return new Date() > new Date(iso)
}

export function getDeadlineTag(iso?: string | null): string {
  if (!iso) return 'Sin fecha límite'
  if (isDeadlinePassed(iso)) return 'Vencida'
  const days = Math.ceil((new Date(iso).getTime() - new Date().getTime()) / (1000 * 60 * 60 * 24))
  return days <= 3 ? `Vence en ${days} día(s)` : `Vence en ${days} días`
}

export function formatTecNMDate(iso?: string | null): string {
  if (!iso) return '—'
  const d = new Date(iso)
  if (isNaN(d.getTime())) return '—'
  const MONTHS = ['Ene', 'Feb', 'Mar', 'Abr', 'May', 'Jun', 'Jul', 'Ago', 'Sep', 'Oct', 'Nov', 'Dic']
  return `${String(d.getDate()).padStart(2, '0')} ${MONTHS[d.getMonth()]} ${d.getFullYear()}`
}

export function getProjectStatusSpanish(status?: string | null): string {
  if (!status) return 'Sin Registro'
  const s = String(status).toLowerCase().trim()
  return STATUS_LABELS[s] || s.charAt(0).toUpperCase() + s.slice(1)
}

export function getStudentStatusVariant(status?: string | null): string {
  if (!status) return 'navy'
  const s = String(status).toLowerCase().trim()
  if (['completed', 'completado', 'approved', 'aprobado', 'in_progress', 'en_progreso'].includes(s)) return 'emerald'
  if (['pending', 'under_review', 'proposed', 'pendiente'].includes(s)) return 'gold'
  if (['rejected', 'rechazado', 'correcciones'].includes(s)) return 'warning'
  return 'navy'
}

export function getProjectWeekProgress(project: any): number {
  if (!project) return 0
  const s = String(project.status || '').toLowerCase()
  if (s === 'completed') return TOTAL_WEEKS
  if (s === 'draft' || s === 'rejected' || s === 'pending') return 0
  return project.completedWeeks || (s === 'in_progress' ? 14 : 0)
}

export function getProjectWeekPercent(project: any): number {
  const weeks = getProjectWeekProgress(project)
  return Math.min(100, Math.round((weeks / TOTAL_WEEKS) * 100))
}

export function useDashboard() {
  const authStore = useAuthStore()

  const CAREERS = ref<Record<string | number, string>>({
    1: 'Ing. Informática',
    2: 'Ing. Industrial',
    3: 'Ing. Mecatrónica',
    4: 'Ing. en Energías Renovables',
    5: 'Ing. Electrónica',
    6: 'Ing. en Gestión Empresarial',
    7: 'Ing. Mecánica',
  })
  const careersList = ref<any[]>([])

  async function loadCareersCatalog() {
    try {
      const res = await fetchAllCareers()
      const list = Array.isArray(res) ? res : (res?.data || [])
      if (list.length > 0) {
        careersList.value = list
        list.forEach((c: any) => {
          CAREERS.value[c.id] = c.name
        })
      }
    } catch {}
  }

  const isLoading = ref(true)
  const adminMetrics = ref<any>({})
  const recentProjects = ref<any[]>([])
  const pendingProjects = ref<any[]>([])
  const companiesList = ref<any[]>([])
  const advisorsList = ref<any[]>([])
  const alertMessage = ref('')
  const alertType = ref('info')

  function showAlert(message: string, type = 'info') {
    alertMessage.value = message
    alertType.value = type
    setTimeout(() => {
      if (alertMessage.value === message) {
        alertMessage.value = ''
      }
    }, 5000)
  }

  const selectedCareerFilter = ref(
    authStore.isCareerHead && authStore.userCareerId
      ? String(authStore.userCareerId)
      : authStore.isCoordinator && authStore.userCareerIds.length > 0
      ? String(authStore.userCareerIds[0])
      : 'all'
  )

  const availableDashboardCareers = computed(() => {
    const base = careersList.value.length > 0 ? careersList.value : [
      { id: 4, name: 'Ing. en Energías Renovables' },
      { id: 1, name: 'Ing. Informática' },
      { id: 3, name: 'Ing. Mecatrónica' },
      { id: 2, name: 'Ing. Industrial' },
      { id: 5, name: 'Ing. Electrónica' },
      { id: 6, name: 'Ing. en Gestión Empresarial' },
      { id: 7, name: 'Ing. Mecánica' },
    ]
    if (authStore.isCoordinator && authStore.userCareerIds.length > 0) {
      const allowed = authStore.userCareerIds.map(Number)
      return base.filter((c: any) => allowed.includes(Number(c.id)))
    }
    return base
  })

  // Datos para Estudiante
  const studentProfile = ref<any>(null)
  const studentProjects = ref<any[]>([])
  const studentDocs = ref<any[]>([])
  const studentDeadlinesInfo = ref<any>(null)
  const completedWeeksCount = ref(0)

  // Datos para Asesor
  const advisorProfile = ref<any>(null)
  const advisorProjects = ref<any[]>([])

  // Datos para Jefe de Carrera
  const careerStudents = ref<any[]>([])
  const careerAdvisors = ref<any[]>([])

  const unassignedStudents = computed(() => careerStudents.value.filter((s) => !s.advisorId))
  const assignedStudentsCount = computed(() => careerStudents.value.filter((s) => !!s.advisorId).length)
  const totalStudentsCount = computed(() => adminMetrics.value?.totalStudents ?? careerStudents.value.length ?? 0)
  const effectiveAssignedCount = computed(() => adminMetrics.value?.studentsWithAdvisor ?? assignedStudentsCount.value ?? 0)
  const effectiveUnassignedCount = computed(() => adminMetrics.value?.studentsWithoutAdvisor ?? unassignedStudents.value.length ?? 0)

  const eligibleStudentsCount = computed(() => {
    if (adminMetrics.value?.eligibleStudentsForAdvisor != null && adminMetrics.value.eligibleStudentsForAdvisor > 0) {
      return adminMetrics.value.eligibleStudentsForAdvisor
    }
    const assigned = effectiveAssignedCount.value
    const unassigned = effectiveUnassignedCount.value
    if (assigned + unassigned > 0) return assigned + unassigned
    return totalStudentsCount.value
  })

  const assignmentCoveragePercent = computed(() => {
    const total = eligibleStudentsCount.value
    if (!total) return 100
    return Math.min(100, Math.round((effectiveAssignedCount.value / total) * 100))
  })

  const selectedAdvisorForModal = ref<number | string | null>(null)
  const isWorkloadModalOpen = ref(false)

  const activeCareerHeadTab = ref<'jefatura' | 'asesoria'>(
    localStorage.getItem('tecnm_ch_active_tab') === 'asesoria' ? 'asesoria' : 'jefatura'
  )

  watch(activeCareerHeadTab, (val) => {
    try {
      localStorage.setItem('tecnm_ch_active_tab', val)
    } catch {}
  })

  const jefaturaPendingBadge = computed(() => {
    const unassigned = effectiveUnassignedCount.value || 0
    const pendingDictamen = adminMetrics.value?.pendingProjects ?? pendingProjects.value?.length ?? 0
    return unassigned + pendingDictamen
  })

  const advisorActiveCount = computed(() => advisorProjects.value.length)

  const advisorApprovedOrProgressCount = computed(() =>
    advisorProjects.value.filter((p) => {
      const st = String(p.status || '').toLowerCase()
      return st === 'approved' || st === 'inprogress' || st === 'in_progress'
    }).length
  )

  const advisorReviewOrPendingCount = computed(() =>
    advisorProjects.value.filter((p) => {
      const st = String(p.status || '').toLowerCase()
      return st === 'under_review' || st === 'underreview' || st === 'pending' || st === 'draft'
    }).length
  )

  const collapsedTables = ref<Record<string, boolean>>({
    pendingAcceptance: true,
    adminRecent: true,
    adminPending: true,
    careerMonitor: true,
    careerUnassigned: true,
    careerProjects: true,
    careerAdvisorProjects: false,
    deptPending: true,
    deptRecent: true,
    vinculacionCompanies: true,
    vinculacionReady: true,
    directorDistribution: true,
    advisorProjects: true,
  })

  function toggleTableCollapse(key: string) {
    collapsedTables.value[key] = !collapsedTables.value[key]
  }

  const pendingAcceptanceList = ref<any[]>([])
  const isPendingAcceptanceLoading = ref(false)

  async function loadPendingAcceptance() {
    if (authStore.currentRole === 'student') return
    isPendingAcceptanceLoading.value = true
    try {
      const params: Record<string, any> = {}
      if (selectedCareerFilter.value !== 'all') {
        params.careerId = selectedCareerFilter.value
      }
      const res = await fetchPendingAcceptanceDocuments(params)
      pendingAcceptanceList.value = Array.isArray(res) ? res : (res?.data || [])
    } catch (err) {
      console.error('Error al cargar alumnos sin carta de aceptación:', err)
      pendingAcceptanceList.value = []
    } finally {
      isPendingAcceptanceLoading.value = false
    }
  }

  function openAdvisorWorkloadModal(advId: number | string) {
    selectedAdvisorForModal.value = advId
    isWorkloadModalOpen.value = true
  }

  const advisorWorkloadSearch = ref('')

  const advisorWorkloadList = computed(() =>
    careerAdvisors.value
      .map((adv) => {
        const count = careerStudents.value.filter((s) => Number(s.advisorId) === Number(adv.id)).length
        const initials = (adv.fullName || adv.name || 'NN')
          .trim()
          .split(/\s+/)
          .map((p: string) => p[0])
          .slice(0, 2)
          .join('')
          .toUpperCase()
        return {
          id: adv.id,
          name: adv.fullName || adv.name,
          title: adv.title,
          count,
          initials,
          percent: Math.min(Math.round((count / 5) * 100), 100),
        }
      })
      .sort((a, b) => b.count - a.count)
  )

  const filteredAdvisorWorkload = computed(() => {
    let list = advisorWorkloadList.value
    if (advisorWorkloadSearch.value.trim()) {
      const q = advisorWorkloadSearch.value.trim().toLowerCase()
      list = list.filter((a) => (a.name || '').toLowerCase().includes(q) || (a.title || '').toLowerCase().includes(q))
    }
    return list
  })

  const careerHeadActiveProjects = computed(() =>
    recentProjects.value.filter((p) => String(p.status || '').toLowerCase() !== 'draft')
  )

  const recentUnassignedStudents = computed(() => [...unassignedStudents.value].reverse().slice(0, 3))
  const recentActiveProjects = computed(() => [...careerHeadActiveProjects.value].reverse().slice(0, 3))

  const welcomeTitle = computed(() => {
    const role = authStore.currentRole
    if (role === 'admin') return 'Panel de Administración General'
    if (role === 'jefecarrera') return 'Panel de Jefatura y Asesoría Académica'
    if (role === 'coordinadora' || role === 'coordinator') return 'Panel de Coordinación de Carrera'
    if (role === 'departmenthead' || role === 'academic') return 'Panel de la División Académica'
    if (role === 'vinculacion') return 'Panel de Gestión Tecnológica y Vinculación'
    if (role === 'advisor') return 'Portal de Asesoría de Residencias'
    if (role === 'student') return 'Portal del Estudiante Residente'
    if (role === 'director') return 'Panel Ejecutivo de Dirección'
    return 'Panel Principal - Sistema de Residencias'
  })

  const welcomeDescription = computed(() => {
    const role = authStore.currentRole
    if (role === 'admin') return 'Gestión institucional de alumnos, asesores, anteproyectos y reportes de residencia.'
    if (role === 'jefecarrera') return 'Gestión departamental de carrera y seguimiento académico de los residentes a tu cargo.'
    if (role === 'coordinadora' || role === 'coordinator') return 'Consulta de seguimiento académico y anteproyectos de tus carreras asignadas.'
    if (role === 'departmenthead' || role === 'academic') return 'Revisión y dictamen de anteproyectos, asignación de asesores y avance académico.'
    if (role === 'vinculacion') return 'Gestión de empresas receptoras, cartas de presentación, convenios y expedientes.'
    if (role === 'advisor') return 'Seguimiento de los residentes a tu cargo, validación de avances semanales y evaluaciones.'
    if (role === 'student') return 'Seguimiento de tu anteproyecto, avance semanal y expediente digital.'
    if (role === 'director') return 'Vista ejecutiva y consulta global de indicadores del sistema de residencias.'
    return 'Sistema de Residencias Profesionales - TecNM Campus Monclova.'
  })

  const isStaff = computed(() =>
    authStore.isAdmin ||
    authStore.hasRole('departmenthead', 'director', 'vinculacion', 'academic', 'jefecarrera', 'coordinadora', 'coordinator') ||
    (authStore.currentRole !== 'student' && authStore.currentRole !== 'advisor')
  )

  const filteredRecentProjects = computed(() => {
    if (selectedCareerFilter.value === 'all') return recentProjects.value
    return recentProjects.value.filter((p) => String(p.careerId) === String(selectedCareerFilter.value))
  })

  const filteredPendingProjects = computed(() => {
    if (selectedCareerFilter.value === 'all') return pendingProjects.value
    return pendingProjects.value.filter((p) => String(p.careerId) === String(selectedCareerFilter.value))
  })

  const topRecentProjects = computed(() => filteredRecentProjects.value.slice(0, 5))
  const topPendingProjects = computed(() => filteredPendingProjects.value.slice(0, 5))
  const topAdvisorProjects = computed(() => advisorProjects.value.slice(0, 5))
  const topCompanies = computed(() => companiesList.value.slice(0, 5))

  const advisorTotalResidents = computed(() => advisorProjects.value.length)

  const advisorActiveResidents = computed(() =>
    advisorProjects.value.filter((p) => {
      const s = String(p.status || '').toLowerCase()
      return ['in_progress', 'inprogress', 'en_progreso', 'en progreso', 'approved', 'aprobado'].includes(s)
    }).length
  )

  const advisorPendingDictamen = computed(() =>
    advisorProjects.value.filter((p) => {
      const s = String(p.status || '').toLowerCase()
      return ['pending', 'under_review', 'proposed', 'pendiente', 'en_revision', 'en revision'].includes(s)
    }).length
  )

  const advisorCompletedResidents = computed(() =>
    advisorProjects.value.filter((p) => {
      const s = String(p.status || '').toLowerCase()
      return ['completed', 'completado', 'finalizado'].includes(s)
    }).length
  )

  const latestStudentProject = computed(() => {
    if (!studentProjects.value.length) return null
    const activeOnly = studentProjects.value.filter(
      (p) => p.isActive !== false && !['cancelled', 'cancelado'].includes((p.status || '').toLowerCase())
    )
    if (!activeOnly.length) return null

    const priority: Record<string, number> = {
      in_progress: 1,
      approved: 2,
      under_review: 3,
      pending: 4,
      proposed: 5,
      draft: 6,
      completed: 7,
      rejected: 8,
    }
    const sorted = [...activeOnly].sort((a, b) => {
      const pa = priority[(a.status || '').toLowerCase()] || 99
      const pb = priority[(b.status || '').toLowerCase()] || 99
      if (pa !== pb) return pa - pb
      return new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime()
    })
    return sorted[0] || null
  })

  const hasCancelledProjects = computed(() =>
    studentProjects.value.some(
      (p) => ['cancelled', 'cancelado'].includes((p.status || '').toLowerCase()) || p.isActive === false
    )
  )

  const isAccreditationModalOpen = ref(false)
  const isAccreditationResubmit = ref(false)

  function openAccreditationModal(resubmit = false) {
    isAccreditationResubmit.value = resubmit
    isAccreditationModalOpen.value = true
  }

  async function handleAccreditationSuccess(newProject: any) {
    showAlert('¡Constancia de InnovaTecNM enviada a dictamen! Tu trámite está siendo analizado por la Jefatura de Carrera.', 'info')
    if (newProject && newProject.id) {
      const list = [...studentProjects.value]
      const idx = list.findIndex((p) => p.id === newProject.id)
      if (idx !== -1) {
        list[idx] = newProject
      } else {
        list.unshift(newProject)
      }
      studentProjects.value = list
    }
    await loadDashboard()
  }

  const isAccreditationProject = computed(() => {
    if (!latestStudentProject.value) return false
    const t = String(latestStudentProject.value.projectType || '').toLowerCase()
    return t === 'acreditacion_hackatec' || t === 'acreditacion_innovatec'
  })

  const isAccreditationCompleted = computed(() =>
    isAccreditationProject.value && String(latestStudentProject.value?.status || '').toLowerCase() === 'completed'
  )

  const isAccreditationReturned = computed(() =>
    isAccreditationProject.value &&
    String(latestStudentProject.value?.status || '').toLowerCase() === 'draft' &&
    !!latestStudentProject.value?.reviewComments
  )

  const isAccreditationDenied = computed(() => {
    if (!isAccreditationProject.value) return false
    const s = String(latestStudentProject.value?.status || '').toLowerCase()
    return s === 'rejected' || s === 'cancelled'
  })

  const isAccreditationUnderReview = computed(() => {
    if (!isAccreditationProject.value) return false
    const s = String(latestStudentProject.value?.status || '').toLowerCase()
    return (s === 'under_review' || s === 'pending' || s === 'proposed') && !isAccreditationReturned.value
  })

  const isAccreditationActive = computed(() => isAccreditationProject.value && !isAccreditationDenied.value)

  const accreditationStatusLabel = computed(() => {
    if (!latestStudentProject.value) return ''
    if (isAccreditationCompleted.value) return 'Acreditada y Liberada (100%)'
    if (isAccreditationReturned.value) return 'Correcciones Requeridas'
    if (isAccreditationDenied.value) return 'Acreditación No Aprobada'
    return 'En Revisión por Jefatura'
  })

  const accreditationStatusBadgeClass = computed(() => {
    if (isAccreditationCompleted.value) return 'tecnm-badge-approved'
    if (isAccreditationReturned.value || isAccreditationDenied.value) return 'tecnm-badge-rejected'
    return 'tecnm-badge-pending'
  })

  const studentProgressPercent = computed(() =>
    Math.min(100, Math.round((completedWeeksCount.value / TOTAL_WEEKS) * 100))
  )

  const approvedDocsCount = computed(() =>
    studentDocs.value.filter((d) => String(d.status).toLowerCase() === 'approved').length
  )

  const projectStepInfo = computed(() => {
    if (!latestStudentProject.value) return null
    const s = String(latestStudentProject.value.status || '').trim().toLowerCase()

    const isDraft = ['draft', 'borrador'].includes(s)
    const isReview = ['pending', 'pendiente', 'proposed', 'under_review', 'in_review', 'en_revision', 'en revision'].includes(s)
    const isRejected = ['rejected', 'rechazado', 'correcciones', 'correcciones requeridas'].includes(s)
    const isApproved = ['approved', 'aprobado', 'autorizado', 'vigente'].includes(s)
    const isInProgress = ['in_progress', 'inprogress', 'en_progreso', 'en progreso'].includes(s)
    const isCompleted = ['completed', 'completado', 'finalizado'].includes(s)

    return {
      step1: { completed: !isDraft, active: isDraft, label: 'Borrador' },
      line1: !isDraft,
      step2: {
        completed: isApproved || isInProgress || isCompleted,
        active: isReview,
        warning: isRejected,
        label: isRejected ? 'Correcciones' : 'En Revisión',
      },
      line2: isApproved || isInProgress || isCompleted,
      step3: { completed: isInProgress || isCompleted, active: isApproved, label: 'Dictamen Aprobado' },
      line3: isInProgress || isCompleted,
      step4: { completed: isCompleted, active: isInProgress, label: 'En Residencia' },
    }
  })

  const studentInitials = computed(() => {
    if (!studentProfile.value) return 'E'
    const f = studentProfile.value.firstName ? studentProfile.value.firstName[0].toUpperCase() : ''
    const l = studentProfile.value.lastName ? studentProfile.value.lastName[0].toUpperCase() : ''
    return `${f}${l}` || 'E'
  })

  const studentFullName = computed(() => {
    if (!studentProfile.value) return 'Estudiante'
    return [studentProfile.value.firstName, studentProfile.value.lastName, studentProfile.value.lastName2]
      .filter(Boolean)
      .join(' ')
      .trim()
  })

  const studentTasks = computed(() => {
    const tasks: Array<{ text: string; href: string; tag?: string }> = []
    if (!latestStudentProject.value) {
      tasks.push({ text: 'Registrar tu solicitud de anteproyecto o tramitar por InnovaTecNM', href: '/projects/proposal', tag: 'Requerido' })
      return tasks
    }

    if (isAccreditationProject.value) {
      if (isAccreditationDenied.value) {
        tasks.push({ text: 'Acreditación no aprobada. Opciones ordinarias reactivadas', href: '/projects/proposal', tag: 'Reactivado' })
        tasks.push({ text: 'Registrar solicitud de anteproyecto ordinario', href: '/projects/proposal', tag: 'Requerido' })
        return tasks
      }
      return []
    }

    const s = (latestStudentProject.value.status || '').toLowerCase()
    if (s === 'completed') {
      tasks.push({ text: 'Consultar calificaciones oficiales finales', href: '/evaluations/grading', tag: 'Acreditado' })
      tasks.push({ text: 'Descargar constancias del expediente digital', href: '/documents', tag: 'Expediente' })
      tasks.push({ text: 'Consultar cronograma histórico concluido', href: '/activities/schedule', tag: 'Histórico' })
      return tasks
    }
    if (['pending', 'under_review', 'proposed', 'pendiente'].includes(s)) {
      tasks.push({ text: 'Tu anteproyecto está en dictamen por la Academia', href: '/projects/proposal', tag: 'En Proceso' })
      return tasks
    }
    if (s === 'draft') {
      tasks.push({ text: 'Completar y enviar solicitud de anteproyecto a revisión', href: '/projects/proposal', tag: 'Pendiente' })
      return tasks
    }
    if (s === 'rejected') {
      tasks.push({ text: 'Revisar y corregir observaciones de tu anteproyecto', href: '/projects/proposal', tag: 'Urgente' })
      return tasks
    }

    const docsByType: Record<string, any> = {}
    studentDocs.value.forEach((d) => {
      docsByType[d.documentType] = d
    })
    if (!docsByType['carta_aceptacion']) tasks.push({ text: 'Subir Carta de Aceptación / Aprobación de la empresa', href: '/documents', tag: 'Documento' })
    if (completedWeeksCount.value === 0) tasks.push({ text: 'Registrar primer avance en tu cronograma de 26 semanas', href: '/activities/schedule', tag: 'Actividades' })

    return tasks
  })

  async function loadStaffMetrics() {
    try {
      const params: Record<string, any> = {}
      if (selectedCareerFilter.value !== 'all') {
        params.careerId = selectedCareerFilter.value
      } else if (authStore.isCareerHead && authStore.userCareerId) {
        params.careerId = authStore.userCareerId
      }
      const res = await fetchAdminDashboardStats(params)
      adminMetrics.value = res?.data ?? res ?? {}
    } catch (err) {
      console.error('Error al cargar métricas:', err)
    }
  }

  async function loadDashboard() {
    isLoading.value = true
    const role = authStore.currentRole

    try {
      if (isStaff.value) {
        const [, rRes, pRes] = await Promise.all([
          loadStaffMetrics(),
          fetchDashboardProjects({ pageNumber: 1, pageSize: 25 }).catch(() => ({ items: [] })),
          fetchDashboardProjects({ status: 'pending', pageNumber: 1, pageSize: 25 }).catch(() => ({ items: [] })),
        ])

        recentProjects.value = (rRes?.items || rRes?.data?.items || []).filter((p: any) => p.isActive !== false)
        pendingProjects.value = (pRes?.items || pRes?.data?.items || []).filter((p: any) => p.isActive !== false)

        const sideTasks: Promise<any>[] = []
        if (role === 'vinculacion' || role === 'admin') {
          sideTasks.push(
            fetchDashboardCompanies({ pageNumber: 1, pageSize: 10 })
              .then((res) => { companiesList.value = res?.items || res?.data?.items || [] })
              .catch(() => { companiesList.value = [] })
          )
        }

        if (role === 'departmenthead' || role === 'academic') {
          sideTasks.push(
            fetchDashboardAdvisors({ pageNumber: 1, pageSize: 15 })
              .then((res) => { advisorsList.value = res?.items || res?.data?.items || [] })
              .catch(() => { advisorsList.value = [] })
          )
        }

        if (authStore.isCareerHead) {
          sideTasks.push(
            fetchDashboardStudents({ pageSize: 250 })
              .then((res) => { careerStudents.value = res?.items || res?.data?.items || [] })
              .catch(() => { careerStudents.value = [] }),
            fetchDashboardAdvisors({ pageSize: 100 })
              .then((res) => { careerAdvisors.value = res?.items || res?.data?.items || [] })
              .catch(() => { careerAdvisors.value = [] }),
            fetchAdvisorProjects({ pageNumber: 1, pageSize: 50 })
              .then((res) => {
                const rawItems = res?.items || res?.data?.items || (Array.isArray(res) ? res : (Array.isArray(res?.data) ? res.data : []))
                advisorProjects.value = rawItems.filter((p: any) => p.isActive !== false)
              })
              .catch(() => { advisorProjects.value = [] })
          )
          recentProjects.value = recentProjects.value.filter((p) => String(p.status || '').toLowerCase() !== 'draft')
          pendingProjects.value = pendingProjects.value.filter((p) => String(p.status || '').toLowerCase() !== 'draft')
        }

        if (sideTasks.length > 0) {
          await Promise.all(sideTasks)
        }
      } else if (role === 'student') {
        const [sRes, pRes, dLineRes] = await Promise.all([
          fetchCurrentStudentMe({ _t: Date.now() }).catch(() => null),
          fetchMyProjects({ pageNumber: 1, pageSize: 10, includeInactive: true, _t: Date.now() }).catch(() => ({ items: [] })),
          fetchMyDocumentDeadlines({ _t: Date.now() }).catch(() => null),
        ])
        studentProfile.value = sRes?.data ?? sRes ?? null
        studentDeadlinesInfo.value = dLineRes?.data ?? dLineRes ?? null
        const myProjects = pRes?.items || pRes?.data?.items || (Array.isArray(pRes) ? pRes : [])
        if (Array.isArray(myProjects)) {
          studentProjects.value = myProjects
        }

        if (latestStudentProject.value) {
          const [dRes, aRes] = await Promise.all([
            fetchProjectDocuments(latestStudentProject.value.id, { pageNumber: 1, pageSize: 50, _t: Date.now() }).catch(() => ({ items: [] })),
            fetchProjectActivities(latestStudentProject.value.id, { _t: Date.now() }).catch(() => []),
          ])
          studentDocs.value = dRes?.items || dRes?.data?.items || (Array.isArray(dRes) ? dRes : [])

          const completedSet = new Set<number>()
          const activities = Array.isArray(aRes) ? aRes : (Array.isArray(aRes?.data) ? aRes.data : [])
          activities.forEach((act: any) => {
            ;(act.progresses || []).forEach((pr: any) => {
              if (String(pr.status).toLowerCase() === 'completed') completedSet.add(pr.weekNumber)
            })
          })
          completedWeeksCount.value = completedSet.size
        }
      } else if (role === 'advisor') {
        const [advMeRes, advProjRes] = await Promise.all([
          fetchCurrentAdvisorMe().catch(() => null),
          fetchAdvisorProjects({ pageNumber: 1, pageSize: 50 }).catch(async () =>
            fetchDashboardProjects({ pageNumber: 1, pageSize: 50 }).catch(() => ({ items: [] }))
          ),
        ])
        advisorProfile.value = advMeRes?.data ?? advMeRes ?? null
        const rawItems = advProjRes?.items || advProjRes?.data?.items || (Array.isArray(advProjRes) ? advProjRes : (Array.isArray(advProjRes?.data) ? advProjRes.data : []))
        advisorProjects.value = rawItems.filter((p: any) => p.isActive !== false)
      }

      if (authStore.currentRole !== 'student') {
        loadPendingAcceptance()
      }
    } catch (err) {
      console.error('Error al inicializar dashboard:', err)
    } finally {
      isLoading.value = false
    }
  }

  watch(selectedCareerFilter, () => {
    if (isStaff.value) loadStaffMetrics()
    if (authStore.currentRole !== 'student') loadPendingAcceptance()
  })

  onMounted(() => {
    loadCareersCatalog()
    loadDashboard()
  })

  return {
    authStore,
    CAREERS,
    isLoading,
    alertMessage,
    alertType,
    adminMetrics,
    companiesList,
    advisorsList,
    selectedCareerFilter,
    availableDashboardCareers,
    studentProfile,
    studentDeadlinesInfo,
    completedWeeksCount,
    advisorProfile,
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
  }
}
