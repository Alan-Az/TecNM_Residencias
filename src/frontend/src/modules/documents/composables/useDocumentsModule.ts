import { ref, computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/modules/auth'
import { useMutation } from '@/shared/composables/useMutation'
import { useGlobalSearch } from '@/shared/composables/useGlobalSearch'
import { resolveGlobalSearchIds } from '@/shared/api/globalSearch'
import { useAudit } from '@/shared/composables/useAudit'
import { useConfirm } from '@/shared/composables/useConfirm'
import { getUploadErrorMessage } from '@/shared/api'
import {
  fetchMyDocumentDeadlines,
  fetchMissingChecklist,
  fetchAdvisorById,
  assignAdvisorToProject,
  fetchProjectById,
  fetchCurrentStudentProject,
  fetchAllCareers,
  fetchAdvisorOptions,
  fetchDocumentsMatrix,
  exportDocumentsMatrix,
  fetchProjectDocuments,
  uploadDocument,
  downloadDocumentBlob,
  fetchProjectAdvisorySessions,
  updateDocumentStatus,
  deleteDocument,
} from '@/modules/documents/api/documentsApi'

const MONTH_NAMES_ES = [
  'Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio',
  'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre',
]

const rawDocumentTypeLabels: Record<string, string> = {
  carta_aceptacion: 'Carta de Aceptación',
  formato_29: 'Formato 29 (Primer Seguimiento)',
  formato_29v2: 'Formato 29 (Segundo Seguimiento)',
  formato_30: 'Formato 30 (Evaluación Final)',
  carta_terminacion: 'Carta de Terminación',
  avance_1: 'Primer Avance de Residencia',
  avance_2: 'Segundo Avance de Residencia',
  proyecto_final: 'Reporte de Proyecto Final',
  solicitud: 'Solicitud de Residencia',
  dictamen: 'Dictamen de Aprobación',
  manual_usuario: 'Manual de Usuario',
  manual_tecnico: 'Manual Técnico',
  libranza: 'Oficio de Liberación',
  constancia_acreditacion: 'Constancia de Acreditación',
  otro: 'Otro / Evidencia',
}

export const documentTypeLabels: Record<string, string> = new Proxy(rawDocumentTypeLabels, {
  get(target, prop: string | symbol) {
    if (typeof prop !== 'string') return undefined
    const key = prop.toLowerCase()
    if (key in target) return target[key]
    const match = key.match(/^avance_(\d+)$/)
    if (match) {
      const n = parseInt(match[1], 10)
      const ordinals: Record<number, string> = {
        1: 'Primer', 2: 'Segundo', 3: 'Tercer', 4: 'Cuarto', 5: 'Quinto',
        6: 'Sexto', 7: 'Séptimo', 8: 'Octavo', 9: 'Noveno', 10: 'Décimo',
      }
      return `${ordinals[n] || `Avance ${n}`} Avance de Residencia`
    }
    return target[prop]
  },
})

export function formatTecNMDate(iso?: string | null): string {
  if (!iso) return '—'
  const d = new Date(iso)
  if (isNaN(d.getTime())) return '—'
  const day = String(d.getDate()).padStart(2, '0')
  const month = MONTH_NAMES_ES[d.getMonth()]
  const year = d.getFullYear()
  return `${day}/${month}/${year}`
}

export function isDeadlinePassed(deadline?: string | null): boolean {
  if (!deadline) return false
  return new Date() > new Date(deadline)
}

export function getDeadlineStatus(deadline?: string | null): string {
  if (!deadline) return 'Sin fecha límite'
  if (isDeadlinePassed(deadline)) return 'Vencida'
  const daysLeft = Math.ceil((new Date(deadline).getTime() - new Date().getTime()) / (1000 * 60 * 60 * 24))
  if (daysLeft <= 3) return `Vence en ${daysLeft} día(s)`
  return `Vence en ${daysLeft} días`
}

export function formatFileSize(bytes?: number | null): string {
  if (!bytes || bytes === 0) return '0 Bytes'
  const k = 1024
  const sizes = ['Bytes', 'KB', 'MB', 'GB']
  const i = Math.floor(Math.log(bytes) / Math.log(k))
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(2))} ${sizes[i]}`
}

export function useDocumentsModule() {
  const { guardMutation, mutationPending } = useMutation()
  const route = useRoute()
  const router = useRouter()
  const authStore = useAuthStore()
  const { open: openGlobalSearch } = useGlobalSearch()
  const { showAudit } = useAudit()
  const { confirm } = useConfirm()

  const isStudent = computed(() =>
    authStore.hasRole('student') && !authStore.hasRole('admin', 'departmenthead', 'advisor', 'vinculacion', 'director')
  )
  const isAdvisor = computed(() =>
    authStore.hasRole('advisor') && !authStore.hasRole('admin', 'departmenthead')
  )
  const isStaff = computed(() =>
    authStore.hasRole('admin') || authStore.hasRole('departmenthead') || authStore.hasRole('vinculacion') || authStore.hasRole('director')
  )

  function canEvaluateThisDoc(doc: any): boolean {
    if (authStore.isReadOnly) return false
    if (authStore.isAdmin) return true
    const docType = (doc?.documentType || '').toLowerCase()
    if (docType.startsWith('avance_')) {
      return isAdvisor.value
    }
    return isStaff.value || isAdvisor.value
  }

  const canAssignAdvisor = computed(() => {
    if (authStore.isReadOnly) return false
    return (
      authStore.isAdmin ||
      authStore.isCareerHead ||
      authStore.hasRole('admin', 'departmenthead', 'jefecarrera', 'careerhead', 'academic')
    )
  })

  const studentDeadlineInfo = ref<any>({
    formato29Deadline: null,
    formato30Deadline: null,
    formato29Status: 'not_uploaded',
    formato29RejectionReason: null,
    formato29V2Status: 'not_uploaded',
    formato29V2RejectionReason: null,
    formato30Status: 'not_uploaded',
    formato30RejectionReason: null,
    canUploadSecondPhase: false,
    isDocumentBlocked: false,
    blockedReason: null,
  })

  async function fetchStudentDeadlineInfo() {
    if (!isStudent.value) return
    try {
      const res = await fetchMyDocumentDeadlines()
      if (res.data) {
        studentDeadlineInfo.value = res.data
      }
    } catch (err) {
      console.error('Error al cargar fechas límite:', err)
    }
  }

  const viewMode = ref<'matrix' | 'detail'>('matrix')
  const matrixItems = ref<any[]>([])
  const matrixLoading = ref(false)
  const matrixPage = ref(1)
  const matrixPageSize = ref(10)
  const matrixTotalCount = ref(0)
  const matrixTotalPages = ref(0)
  const matrixSearch = ref('')
  const careersList = ref<any[]>([])
  const matrixCareerFilter = ref(
    authStore.isCareerHead && authStore.userCareerId
      ? String(authStore.userCareerId)
      : authStore.isCoordinator && authStore.userCareerIds.length > 0
      ? String(authStore.userCareerIds[0])
      : ''
  )
  const matrixCompletionFilter = ref('')
  const matrixAdvisorFilter = ref('')
  const advisorOptions = ref<any[]>([])
  const isExportingMatrix = ref(false)

  const currentProject = ref<any>(null)
  const documents = ref<any[]>([])
  const isLoading = ref(false)
  const isEmptyState = ref(false)
  const errorMessage = ref('')
  const alertMessage = ref('')
  const alertType = ref('info')

  const canViewAdvisorMissingChecklist = computed(() => {
    if (isStudent.value) return false
    if (!currentProject.value?.id) return false
    return (
      authStore.isAdmin ||
      authStore.isAdvisor ||
      authStore.isCareerHead ||
      authStore.hasRole('advisor', 'asesor', 'jefecarrera', 'careerhead', 'admin')
    )
  })

  const missingChecklist = ref<any>(null)
  const isLoadingMissingChecklist = ref(false)
  const missingChecklistError = ref('')

  async function loadMissingChecklist() {
    if (!canViewAdvisorMissingChecklist.value || !currentProject.value?.id) {
      missingChecklist.value = null
      return
    }
    isLoadingMissingChecklist.value = true
    missingChecklistError.value = ''
    try {
      const res = await fetchMissingChecklist(currentProject.value.id)
      missingChecklist.value = res.data
    } catch (err: any) {
      if (err.response?.status === 403) {
        missingChecklist.value = null
      } else {
        missingChecklistError.value = 'No se pudo cargar el estado de documentos pendientes.'
      }
    } finally {
      isLoadingMissingChecklist.value = false
    }
  }

  watch(
    () => currentProject.value?.id,
    (newId) => {
      if (newId) {
        loadMissingChecklist()
      } else {
        missingChecklist.value = null
      }
    }
  )

  const cartaAceptacionDoc = computed(() =>
    documents.value.find(
      (d) => ['carta_aceptacion', 'carta_aprobacion'].includes((d.documentType || '').toLowerCase()) && d.isActive
    ) || null
  )
  const hasCartaAceptacion = computed(() => !!cartaAceptacionDoc.value)

  const currentAdvisorLoad = ref<number | null>(null)
  const selectedAdvisorId = ref<number | string | null>(null)
  const initialAdvisorItem = ref<any>(null)
  const selectedAdvisorCandidate = ref<any>(null)
  const isAssigningAdvisor = ref(false)

  async function loadCurrentAdvisorInfo() {
    if (!currentProject.value?.advisorId) {
      currentAdvisorLoad.value = null
      initialAdvisorItem.value = null
      selectedAdvisorId.value = null
      return
    }
    selectedAdvisorId.value = currentProject.value.advisorId
    try {
      const advRes = await fetchAdvisorById(currentProject.value.advisorId)
      currentAdvisorLoad.value = advRes.data?.assignedStudentsCount ?? null
      initialAdvisorItem.value = {
        id: currentProject.value.advisorId,
        fullName: currentProject.value.advisorName,
        assignedStudentsCount: advRes.data?.assignedStudentsCount,
      }
    } catch {
      currentAdvisorLoad.value = null
      initialAdvisorItem.value = {
        id: currentProject.value.advisorId,
        fullName: currentProject.value.advisorName,
      }
    }
  }

  const handleAssignAdvisorInExpediente = guardMutation(async () => {
    if (!currentProject.value || !selectedAdvisorId.value) return
    isAssigningAdvisor.value = true
    try {
      await assignAdvisorToProject({
        advisorId: Number(selectedAdvisorId.value),
        projectId: currentProject.value.id,
        advisorType: 'internal',
      })
      const res = await fetchProjectById(currentProject.value.id)
      currentProject.value = res.data
      selectedAdvisorCandidate.value = null
      await loadCurrentAdvisorInfo()
      showAlert('Asesor académico asignado al expediente exitosamente.', 'success')
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al asignar el asesor académico.', 'danger')
    } finally {
      isAssigningAdvisor.value = false
    }
  })

  watch(
    () => currentProject.value?.advisorId,
    () => {
      loadCurrentAdvisorInfo()
    }
  )

  const isProjectCompleted = computed(() => {
    const st = String(currentProject.value?.status || '').toLowerCase()
    return st === 'completed' || currentProject.value?.isCompleted === true
  })

  const isAccreditationProject = computed(() => {
    if (!currentProject.value) return false
    const t = String(currentProject.value?.projectType || '').toLowerCase()
    return t === 'acreditacion_innovatec' || t === 'acreditacion_hackatec'
  })

  const isAccreditationActive = computed(() => {
    if (!isAccreditationProject.value) return false
    const st = String(currentProject.value?.status || '').toLowerCase()
    return !['rejected', 'cancelled'].includes(st)
  })

  const isAccreditationUnderReview = computed(() => {
    if (!isAccreditationProject.value) return false
    const st = String(currentProject.value?.status || '').toLowerCase()
    return ['under_review', 'pending', 'proposed'].includes(st) && !currentProject.value?.reviewComments
  })

  const isAccreditationReturned = computed(() => {
    if (!isAccreditationProject.value) return false
    const st = String(currentProject.value?.status || '').toLowerCase()
    return (st === 'draft' || st === 'rejected') && !!currentProject.value?.reviewComments
  })

  const isAccreditationDenied = computed(() => {
    if (!isAccreditationProject.value) return false
    const st = String(currentProject.value?.status || '').toLowerCase()
    return (st === 'rejected' || st === 'cancelled') && !currentProject.value?.reviewComments
  })

  const isProjectPending = computed(() => {
    const st = String(currentProject.value?.status || '').toLowerCase()
    return ['pending', 'proposed', 'under_review'].includes(st)
  })

  const isProjectDraft = computed(() => String(currentProject.value?.status || '').toLowerCase() === 'draft')
  const isProjectRejected = computed(() => String(currentProject.value?.status || '').toLowerCase() === 'rejected')
  const isProjectApproved = computed(() => {
    const st = String(currentProject.value?.status || '').toLowerCase()
    return ['approved', 'aprobado', 'in_progress', 'inprogress', 'en_progreso', 'completed', 'completado'].includes(st)
  })

  const hasApprovedFormato29 = computed(() =>
    (documents.value || []).some(
      (d) => d.documentType === 'formato_29' && (d.status === 'approved' || d.status === 1) && d.isActive
    )
  )
  const hasApprovedFormato29v2 = computed(() =>
    (documents.value || []).some(
      (d) => d.documentType === 'formato_29v2' && (d.status === 'approved' || d.status === 1) && d.isActive
    )
  )
  const hasApprovedFormato30 = computed(() =>
    (documents.value || []).some(
      (d) => d.documentType === 'formato_30' && (d.status === 'approved' || d.status === 1) && d.isActive
    )
  )
  const hasApprovedCartaTerminacion = computed(() =>
    (documents.value || []).some(
      (d) => d.documentType === 'carta_terminacion' && ['approved', 'uploaded', 1].includes(d.status) && d.isActive
    )
  )

  const activeAdvances = computed(() =>
    (documents.value || []).filter((d) => {
      const t = (d.documentType || '').toLowerCase()
      return t.startsWith('avance_') && d.isActive && d.status !== 'rejected' && d.status !== 2
    })
  )

  const activeAdvancesCount = computed(() => activeAdvances.value.length)
  const hasMinAdvances = computed(() => activeAdvancesCount.value >= 2)

  const nextAdvanceNumber = computed(() => {
    const nums = activeAdvances.value
      .map((d) => {
        const match = (d.documentType || '').toLowerCase().match(/^avance_(\d+)$/)
        return match ? parseInt(match[1], 10) : 0
      })
      .filter((n) => n > 0)
    return nums.length > 0 ? Math.max(...nums) + 1 : 1
  })

  const nextAdvanceLabel = computed(() => {
    const n = nextAdvanceNumber.value
    const ordinals: Record<number, string> = {
      1: 'Primer', 2: 'Segundo', 3: 'Tercer', 4: 'Cuarto', 5: 'Quinto',
      6: 'Sexto', 7: 'Séptimo', 8: 'Octavo', 9: 'Noveno', 10: 'Décimo',
    }
    const prefix = ordinals[n] ? `${ordinals[n]} Avance de Residencia` : `Avance ${n} de Residencia`
    return `${prefix} (${n <= 2 ? 'Obligatorio' : 'Adicional'})`
  })

  const advanceOptionsList = computed(() => {
    const nums = new Set<number>([1, 2])
    nums.add(nextAdvanceNumber.value)
    for (const d of documents.value || []) {
      const match = (d.documentType || '').toLowerCase().match(/^avance_(\d+)$/)
      if (match) nums.add(parseInt(match[1], 10))
    }
    return Array.from(nums).sort((a, b) => a - b)
  })

  const canUploadProyectoFinal = computed(() =>
    hasApprovedFormato29.value &&
    hasApprovedFormato29v2.value &&
    hasApprovedFormato30.value &&
    hasApprovedCartaTerminacion.value &&
    hasMinAdvances.value
  )

  const isProjectReadOnly = computed(() => {
    if (!currentProject.value) return true
    const st = String(currentProject.value?.status || '').toLowerCase()
    return isProjectCompleted.value || st === 'cancelled'
  })

  const canUploadDocument = computed(() => {
    if (authStore.hasRole('vinculacion')) return false
    if (isStaff.value) return true
    if (isAdvisor.value) return !!currentProject.value?.id && !isProjectReadOnly.value
    if (!currentProject.value?.id) return false
    if (isAccreditationActive.value) {
      const st = String(currentProject.value?.status || '').toLowerCase()
      return st !== 'cancelled'
    }
    return !isProjectReadOnly.value
  })

  function isAdvanceDoc(doc: any): boolean {
    const t = (doc?.documentType || '').toLowerCase()
    return t.startsWith('avance_') || t === 'proyecto_final'
  }

  const pageNumber = ref(1)
  const pageSize = ref(10)
  const totalCount = ref(0)
  const totalPages = ref(0)
  const search = ref('')
  const sortBy = ref('UploadedAt')
  const sortDir = ref('desc')
  const includeInactive = ref(false)

  const isUploadModalOpen = ref(false)
  const isPreviewModalOpen = ref(false)
  const isStatusModalOpen = ref(false)
  const isSubmitting = ref(false)

  const uploadForm = ref<{ projectId: number | string | null; documentType: string; file: File | null }>({
    projectId: null,
    documentType: '',
    file: null,
  })
  const uploadInitialProject = ref<any>(null)
  const uploadPreviewUrl = ref<string | null>(null)
  const uploadPreviewType = ref('')

  const previewDoc = ref<any>(null)
  const previewObjectUrl = ref<string | null>(null)

  const statusForm = ref({
    id: null as number | null,
    typeLabel: '',
    fileName: '',
    documentType: '',
    status: 'approved',
    rejectionReason: '',
  })

  function showAlert(message: string, type = 'info') {
    alertMessage.value = message
    alertType.value = type
    setTimeout(() => {
      if (alertMessage.value === message) {
        alertMessage.value = ''
      }
    }, 5000)
  }

  const selectedProjectText = computed(() => {
    if (!currentProject.value) {
      return isStudent.value ? 'Sin anteproyecto activo' : 'Seleccione un anteproyecto'
    }
    const title = currentProject.value.title || currentProject.value.name || 'Anteproyecto'
    const student = currentProject.value.studentName || currentProject.value.student_name || ''
    const ctrl = currentProject.value.studentControlNumber || currentProject.value.student_control_number || ''
    const studentInfo = student ? ` (Alumno: ${student}${ctrl ? ' - ' + ctrl : ''})` : ''
    return `${title}${studentInfo}`
  })

  const projectStatusBadgeClass = computed(() => {
    if (!currentProject.value) return 'tecnm-badge-neutral'
    const st = String(currentProject.value.status || '').toLowerCase()
    if (st === 'completed' || st === 'approved') return 'tecnm-badge-approved'
    if (st === 'in_progress' || st === 'pending' || st === 'under_review' || st === 'proposed') return 'tecnm-badge-pending'
    if (st === 'rejected' || st === 'cancelled') return 'tecnm-badge-rejected'
    return 'tecnm-badge-neutral'
  })

  const projectStatusLabel = computed(() => {
    if (!currentProject.value) return isStudent.value ? 'Sin anteproyecto' : 'No seleccionado'
    const st = String(currentProject.value.status || '').toLowerCase()
    if (st === 'completed') return 'Concluido / Acreditado'
    if (st === 'in_progress') return 'En Desarrollo'
    if (st === 'approved') return 'Aprobado'
    if (st === 'pending' || st === 'under_review' || st === 'proposed') return 'En Revisión'
    if (st === 'draft') return 'Borrador'
    if (st === 'rejected') return 'Con Observaciones'
    if (st === 'cancelled') return 'Cancelado'
    return st
  })

  async function loadCareers() {
    try {
      const res = await fetchAllCareers()
      careersList.value = res.data || []
    } catch {}
  }

  async function loadAdvisors() {
    try {
      const res = await fetchAdvisorOptions()
      advisorOptions.value = res.data || []
    } catch {}
  }

  async function loadMatrix() {
    matrixLoading.value = true
    try {
      const matchedIds = await resolveGlobalSearchIds('PROJECTS', matrixSearch.value, 'active')
      if (matchedIds && matchedIds.size === 0) {
        matrixItems.value = []
        matrixTotalCount.value = 0
        matrixTotalPages.value = 1
        return
      }
      const params: Record<string, any> = {
        pageNumber: matchedIds ? 1 : matrixPage.value,
        pageSize: matchedIds ? 200 : matrixPageSize.value,
      }
      if (matrixCareerFilter.value) params.careerId = matrixCareerFilter.value
      if (matrixAdvisorFilter.value) params.advisorId = matrixAdvisorFilter.value
      if (matrixCompletionFilter.value) params.completionStatus = matrixCompletionFilter.value

      const res = await fetchDocumentsMatrix(params)
      const data = res.data || {}
      let list = data.items || []
      if (matchedIds) {
        list = list.filter((m: any) => matchedIds.has(Number(m.projectId ?? m.id)))
        matrixItems.value = list
        matrixTotalCount.value = list.length
        matrixTotalPages.value = 1
      } else {
        matrixItems.value = list
        matrixTotalCount.value = data.totalCount || 0
        matrixTotalPages.value = data.totalPages || 0
      }
    } catch (err) {
      console.error('Error al cargar matriz de expedientes:', err)
      showAlert('Error al consultar matriz de expedientes.', 'danger')
    } finally {
      matrixLoading.value = false
    }
  }

  function onMatrixPageChange(p: number) {
    matrixPage.value = p
    loadMatrix()
  }

  function handleMatrixSearch() {
    matrixPage.value = 1
    loadMatrix()
  }

  async function handleExportMatrixExcel() {
    if (isExportingMatrix.value) return
    isExportingMatrix.value = true
    try {
      const params: Record<string, any> = {}
      if (matrixSearch.value.trim()) params.search = matrixSearch.value.trim()
      if (matrixCareerFilter.value) params.careerId = matrixCareerFilter.value
      if (matrixAdvisorFilter.value) params.advisorId = matrixAdvisorFilter.value
      if (matrixCompletionFilter.value) params.completionStatus = matrixCompletionFilter.value

      const res = await exportDocumentsMatrix(params)
      const blob = new Blob([res.data], {
        type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      })
      const url = window.URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `expedientes_digitales_${new Date().toISOString().slice(0, 10)}.xlsx`
      document.body.appendChild(link)
      link.click()
      document.body.removeChild(link)
      window.URL.revokeObjectURL(url)
      showAlert('Archivo Excel descargado correctamente.', 'success')
    } catch {
      showAlert('Error al descargar el archivo Excel de expedientes.', 'danger')
    } finally {
      isExportingMatrix.value = false
    }
  }

  async function openProjectDetail(item: any) {
    isLoading.value = true
    try {
      const res = await fetchProjectById(item.projectId)
      currentProject.value = res.data
      viewMode.value = 'detail'
      pageNumber.value = 1
      await loadDocuments()
      await loadCurrentAdvisorInfo()
    } catch {
      showAlert('No se pudo cargar el expediente del proyecto.', 'danger')
    } finally {
      isLoading.value = false
      loadMissingChecklist()
    }
  }

  function backToMatrix() {
    viewMode.value = 'matrix'
    loadMatrix()
  }

  async function initPage() {
    if (isStudent.value) {
      viewMode.value = 'detail'
      await resolveStudentProject()
      if (route.query.action === 'upload' || route.query.documentType) {
        await openUploadModal()
        if (route.query.documentType) {
          uploadForm.value.documentType = String(route.query.documentType)
        }
      }
    } else {
      await Promise.all([loadCareers(), loadAdvisors()])
      const qPid = route.query.projectId
      if (qPid) {
        try {
          const res = await fetchProjectById(String(qPid))
          if (res.data) {
            currentProject.value = res.data
            viewMode.value = 'detail'
            await loadDocuments()
            await loadCurrentAdvisorInfo()
            return
          }
        } catch {}
      }
      viewMode.value = 'matrix'
      await loadMatrix()
    }
  }

  async function resolveStudentProject() {
    isLoading.value = true
    errorMessage.value = ''
    try {
      const res = await fetchCurrentStudentProject()
      if (res.data && res.data.id) {
        currentProject.value = res.data
        await loadDocuments()
      } else {
        currentProject.value = null
        documents.value = []
      }
    } catch (err: any) {
      currentProject.value = null
      documents.value = []
      if (err.response?.status !== 404) {
        errorMessage.value = 'Error al consultar los documentos del expediente.'
      }
    } finally {
      isLoading.value = false
      loadMissingChecklist()
    }
  }

  async function selectProject(project: any) {
    if (!project || !project.id) return
    currentProject.value = project
    viewMode.value = 'detail'
    pageNumber.value = 1
    errorMessage.value = ''
    await loadDocuments()

    if (!project.studentName && !project.student_name) {
      try {
        const res = await fetchProjectById(project.id)
        if (res.data) {
          currentProject.value = { ...project, ...res.data }
        }
      } catch {}
    }
    await loadCurrentAdvisorInfo()
  }

  async function loadDocuments() {
    if (!currentProject.value?.id) {
      documents.value = []
      totalCount.value = 0
      totalPages.value = 0
      return
    }

    isLoading.value = true
    errorMessage.value = ''

    try {
      const matchedIds = await resolveGlobalSearchIds('DOCUMENTS', search.value, includeInactive.value ? 'all' : 'active')
      if (matchedIds && matchedIds.size === 0) {
        documents.value = []
        totalCount.value = 0
        totalPages.value = 1
        return
      }
      const params = {
        pageNumber: matchedIds ? 1 : pageNumber.value,
        pageSize: matchedIds ? 200 : pageSize.value,
        sortBy: sortBy.value,
        sortDir: sortDir.value,
        includeInactive: includeInactive.value,
      }

      const res = await fetchProjectDocuments(currentProject.value.id, params)
      const data = res.data || {}
      let items = (data.items || []).filter(
        (d: any) => d.documentType !== 'anteproyecto' && d.documentType !== 'carta_presentacion'
      )
      if (matchedIds) {
        items = items.filter((d: any) => matchedIds.has(Number(d.id)))
        documents.value = items
        totalCount.value = items.length
        totalPages.value = 1
      } else {
        documents.value = items
        totalCount.value = data.totalCount || 0
        totalPages.value = data.totalPages || 0
      }
    } catch (err: any) {
      errorMessage.value =
        err.response?.data?.message || 'Error al obtener los documentos del expediente.'
      documents.value = []
      totalCount.value = 0
      totalPages.value = 0
    } finally {
      isLoading.value = false
      loadMissingChecklist()
    }
  }

  function openProjectPicker() {
    openGlobalSearch({
      initialSource: 'PROJECTS',
      onSelect: (item: any) => {
        if (item && item.id) {
          selectProject(item)
        }
      },
    })
  }

  function toggleSort(field: string) {
    if (sortBy.value.toLowerCase() === field.toLowerCase()) {
      sortDir.value = sortDir.value === 'asc' ? 'desc' : 'asc'
    } else {
      sortBy.value = field
      sortDir.value = 'asc'
    }
    pageNumber.value = 1
    loadDocuments()
  }

  function changePage(page: number) {
    pageNumber.value = page
    loadDocuments()
  }

  async function openUploadModal() {
    if (!currentProject.value?.id) {
      showAlert('Debe seleccionar o registrar un anteproyecto primero.', 'warning')
      return
    }

    if (isAccreditationActive.value) {
      const st = String(currentProject.value?.status || '').toLowerCase()
      if (st === 'cancelled') {
        showAlert('El anteproyecto se encuentra cancelado. No se permiten cargas.', 'warning')
        return
      }
      uploadForm.value = {
        projectId: currentProject.value?.id || null,
        documentType: 'constancia_acreditacion',
        file: null,
      }
      uploadInitialProject.value = currentProject.value
        ? { id: currentProject.value.id, title: currentProject.value.title || 'Anteproyecto' }
        : null
      clearLocalPreview()
      isUploadModalOpen.value = true
      return
    }

    if (isStudent.value) {
      await fetchStudentDeadlineInfo()
      if (studentDeadlineInfo.value.isDocumentBlocked) {
        showAlert(studentDeadlineInfo.value.blockedReason || 'Acceso restringido: Las fechas límite han vencido. Únicamente puede cargar los formatos requeridos pendientes.', 'warning')
      }
    }

    if (!isStaff.value && isProjectReadOnly.value) {
      if (isProjectCompleted.value) {
        showAlert('El expediente de este proyecto concluido se encuentra en modo solo lectura.', 'info')
      } else {
        showAlert('El anteproyecto se encuentra cancelado. No se permiten cargas.', 'warning')
      }
      return
    }

    let defaultDocType = (!hasCartaAceptacion.value && !isAccreditationProject.value) ? 'carta_aceptacion' : ''
    if (!isAccreditationProject.value && (cartaAceptacionDoc.value?.status !== 'approved' || isProjectRejected.value)) {
      defaultDocType = 'carta_aceptacion'
    }
    if (route.query.documentType) {
      defaultDocType = String(route.query.documentType)
    }
    if (isStudent.value && studentDeadlineInfo.value.isDocumentBlocked && defaultDocType !== 'carta_aceptacion') {
      if (studentDeadlineInfo.value.formato29Status !== 'approved') {
        defaultDocType = 'formato_29'
      } else if (studentDeadlineInfo.value.formato29V2Status !== 'approved' && studentDeadlineInfo.value.formato30Status === 'approved') {
        defaultDocType = 'formato_29v2'
      } else if (studentDeadlineInfo.value.formato30Status !== 'approved' && studentDeadlineInfo.value.formato29V2Status === 'approved') {
        defaultDocType = 'formato_30'
      } else {
        defaultDocType = 'formato_29v2'
      }
    }

    uploadForm.value = {
      projectId: currentProject.value?.id || null,
      documentType: defaultDocType,
      file: null,
    }
    uploadInitialProject.value = currentProject.value
      ? { id: currentProject.value.id, title: currentProject.value.title || 'Anteproyecto' }
      : null
    clearLocalPreview()
    isUploadModalOpen.value = true
  }

  function closeUploadModal() {
    isUploadModalOpen.value = false
    clearLocalPreview()
  }

  async function openResubmitModal(doc: any) {
    await openUploadModal()
    if (doc?.documentType) {
      uploadForm.value.documentType = doc.documentType
    }
  }

  function onFileSelected(e: Event) {
    const input = e.target as HTMLInputElement
    const file = input.files?.[0]
    if (!file) {
      clearLocalPreview()
      return
    }

    const allowed = ['.pdf', '.jpg', '.jpeg', '.png', '.doc', '.docx']
    const ext = '.' + (file.name.split('.').pop() || '').toLowerCase()
    if (!allowed.includes(ext)) {
      showAlert('No se pudo seleccionar: formato no permitido (solo PDF, Word .doc/.docx, JPG o PNG).', 'danger')
      input.value = ''
      clearLocalPreview()
      return
    }

    if (file.size > 5 * 1024 * 1024) {
      showAlert('No se pudo seleccionar: el archivo supera el límite permitido de 5MB.', 'danger')
      input.value = ''
      clearLocalPreview()
      return
    }

    uploadForm.value.file = file
    if (uploadPreviewUrl.value) URL.revokeObjectURL(uploadPreviewUrl.value)
    uploadPreviewUrl.value = URL.createObjectURL(file)
    if (file.type.startsWith('image/')) {
      uploadPreviewType.value = 'image'
    } else if (ext === '.doc' || ext === '.docx') {
      uploadPreviewType.value = 'word'
    } else {
      uploadPreviewType.value = 'pdf'
    }
  }

  function clearLocalPreview() {
    if (uploadPreviewUrl.value) {
      URL.revokeObjectURL(uploadPreviewUrl.value)
      uploadPreviewUrl.value = null
    }
    uploadPreviewType.value = ''
    uploadForm.value.file = null
  }

  const handleUploadSubmit = guardMutation(async () => {
    const projectId = uploadForm.value.projectId || currentProject.value?.id
    if (!projectId) {
      showAlert('Debe seleccionar un proyecto válido.', 'warning')
      return
    }
    if (!uploadForm.value.documentType) {
      showAlert('Debe seleccionar el tipo de documento.', 'warning')
      return
    }
    if (!uploadForm.value.file) {
      showAlert('Seleccione un archivo PDF o imagen válido.', 'danger')
      return
    }

    const subsequentFormats = ['formato_29', 'formato_29v2', 'formato_30', 'carta_terminacion', 'proyecto_final']
    const isAdvanceUpload = uploadForm.value.documentType.toLowerCase().startsWith('avance_')
    if (!isAccreditationProject.value && (subsequentFormats.includes(uploadForm.value.documentType.toLowerCase()) || isAdvanceUpload)) {
      if (!hasCartaAceptacion.value) {
        showAlert('Es obligatorio registrar y validar la Carta de Aceptación oficial antes de cargar formatos o avances posteriores.', 'warning')
        return
      }
    }

    if (isStudent.value) {
      if (!isAccreditationProject.value) {
        const isCartaType = ['carta_aceptacion', 'carta_aprobacion'].includes(uploadForm.value.documentType.toLowerCase())
        if (!hasCartaAceptacion.value && !isCartaType) {
          showAlert('Es obligatorio registrar y subir tu Carta de Aceptación oficial antes de entregar otros formatos o avances de residencia.', 'warning')
          return
        }
      }

      const tipoSeleccionado = uploadForm.value.documentType.toLowerCase()
      if ((tipoSeleccionado === 'formato_29v2' || tipoSeleccionado === 'formato_30') && !studentDeadlineInfo.value.canUploadSecondPhase) {
        showAlert('No se puede subir Formato 29 (segunda entrega) ni Formato 30. Primero debe ser validado y aprobado el Formato 29 por la Coordinación.', 'warning')
        return
      }

      const isPreApprovalFormat = ['carta_aceptacion', 'carta_aprobacion', 'constancia_acreditacion'].includes(tipoSeleccionado)
      if (studentDeadlineInfo.value.isDocumentBlocked && !isPreApprovalFormat) {
        if (studentDeadlineInfo.value.formato29Status !== 'approved' && tipoSeleccionado !== 'formato_29') {
          showAlert('La fecha límite del Formato 29 ha vencido. Únicamente tiene permitido cargar el Formato 29 pendiente.', 'warning')
          return
        }
        if ((studentDeadlineInfo.value.formato29V2Status !== 'approved' || studentDeadlineInfo.value.formato30Status !== 'approved') &&
            tipoSeleccionado !== 'formato_29v2' && tipoSeleccionado !== 'formato_30') {
          showAlert('La fecha límite para los formatos finales ha vencido. Únicamente tiene permitido cargar el Formato 29v2 o Formato 30.', 'warning')
          return
        }
      }
    }

    if (uploadForm.value.documentType === 'proyecto_final') {
      const existingDocs = documents.value || []
      const isF29Approved = existingDocs.some((d) => d.documentType === 'formato_29' && (d.status === 'approved' || d.status === 1) && d.isActive)
      const isF29v2Approved = existingDocs.some((d) => d.documentType === 'formato_29v2' && (d.status === 'approved' || d.status === 1) && d.isActive)
      const isF30Approved = existingDocs.some((d) => d.documentType === 'formato_30' && (d.status === 'approved' || d.status === 1) && d.isActive)
      const isCTerminacionApproved = existingDocs.some((d) => d.documentType === 'carta_terminacion' && ['approved', 'uploaded', 1].includes(d.status) && d.isActive)
      const curAdvances = existingDocs.filter((d) => (d.documentType || '').toLowerCase().startsWith('avance_') && d.isActive && d.status !== 'rejected' && d.status !== 2)

      const missing: string[] = []
      if (!isF29Approved) missing.push('Formato 29 (Primer Seguimiento)')
      if (!isF29v2Approved) missing.push('Formato 29 (Segundo Seguimiento)')
      if (!isF30Approved) missing.push('Formato 30 (Evaluación Final)')
      if (!isCTerminacionApproved) missing.push('Carta de Terminación')
      if (curAdvances.length < 2) missing.push(`Al menos 2 avances de residencia registrados (actuales: ${curAdvances.length})`)

      if (missing.length > 0) {
        showAlert(`Para subir el Reporte de Proyecto Final es obligatorio contar con los siguientes documentos válidos: ${missing.join(', ')}.`, 'warning')
        return
      }
    }

    if (isStudent.value && !isProjectApproved.value) {
      const preApprovalAllowed = ['carta_aceptacion', 'carta_aprobacion', 'constancia_acreditacion']
      if (!preApprovalAllowed.includes(uploadForm.value.documentType)) {
        showAlert('En esta etapa previa al dictamen, solo se requiere subir tu Carta de Aceptación de la empresa.', 'warning')
        return
      }
    }

    isSubmitting.value = true
    const formData = new FormData()
    formData.append('projectId', String(projectId))
    formData.append('documentType', uploadForm.value.documentType)
    formData.append('file', uploadForm.value.file)

    try {
      await uploadDocument(formData)
      showAlert('¡Documento subido correctamente al expediente!', 'success')
      closeUploadModal()
      if (viewMode.value === 'matrix') {
        await loadMatrix()
      }
      if (currentProject.value?.id) {
        await loadDocuments()
      }
    } catch (err: any) {
      showAlert(getUploadErrorMessage(err, 'subir el documento'), 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  async function openPreviewModal(doc: any) {
    previewDoc.value = doc
    isPreviewModalOpen.value = true
    if (previewObjectUrl.value) {
      URL.revokeObjectURL(previewObjectUrl.value)
      previewObjectUrl.value = null
    }

    try {
      const res = await downloadDocumentBlob(doc.id)
      previewObjectUrl.value = URL.createObjectURL(res.data)
    } catch {
      showAlert('No se pudo cargar la vista previa del documento.', 'danger')
    }
  }

  function closePreviewModal() {
    isPreviewModalOpen.value = false
    if (previewObjectUrl.value) {
      URL.revokeObjectURL(previewObjectUrl.value)
      previewObjectUrl.value = null
    }
    previewDoc.value = null
  }

  async function downloadDocument(doc: any) {
    if (!doc?.id) return
    try {
      const res = await downloadDocumentBlob(doc.id)
      const url = window.URL.createObjectURL(new Blob([res.data]))
      const link = document.createElement('a')
      link.href = url
      link.setAttribute('download', doc.fileName || 'documento.pdf')
      document.body.appendChild(link)
      link.click()
      link.remove()
      window.URL.revokeObjectURL(url)
    } catch {
      showAlert('Error al descargar el documento.', 'danger')
    }
  }

  async function openStatusModal(doc: any) {
    const typeLabel = documentTypeLabels[doc.documentType] || doc.documentType
    statusForm.value = {
      id: doc.id,
      typeLabel,
      fileName: doc.fileName,
      documentType: (doc.documentType || '').toLowerCase(),
      status: doc.status || 'approved',
      rejectionReason: doc.rejectionReason || '',
    }
    isStatusModalOpen.value = true
    if (previewObjectUrl.value) {
      URL.revokeObjectURL(previewObjectUrl.value)
      previewObjectUrl.value = null
    }

    try {
      const res = await downloadDocumentBlob(doc.id)
      previewObjectUrl.value = URL.createObjectURL(res.data)
    } catch {}
  }

  function closeStatusModal() {
    isStatusModalOpen.value = false
    if (previewObjectUrl.value) {
      URL.revokeObjectURL(previewObjectUrl.value)
      previewObjectUrl.value = null
    }
  }

  function openAdvisorUpdateModal(doc: any) {
    if (!currentProject.value?.id) return
    uploadForm.value = {
      projectId: currentProject.value.id,
      documentType: (doc.documentType || '').toLowerCase(),
      file: null,
    }
    uploadInitialProject.value = currentProject.value
      ? { id: currentProject.value.id, title: currentProject.value.title || 'Anteproyecto' }
      : null
    clearLocalPreview()
    isUploadModalOpen.value = true
  }

  const handleSaveStatus = guardMutation(async () => {
    if (!statusForm.value.id) return
    if (statusForm.value.status === 'rejected' && currentProject.value?.id) {
      try {
        const sesRes = await fetchProjectAdvisorySessions(currentProject.value.id)
        const sessionsList = sesRes?.items || (Array.isArray(sesRes) ? sesRes : [])
        if (sessionsList.length > 0) {
          const scheduleAnother = await confirm({
            title: 'Asesoría ya registrada para este proyecto',
            message: 'Ya registraste previamente la asesoría de este avance de residencia. ¿Deseas agendar otra asesoría o dejar sin agendar ya que ya se revisó?',
            okText: 'Agendar Otra Asesoría',
            cancelText: 'Dejar Sin Agendar (Regresar Documento)',
          })
          if (scheduleAnother) {
            await router.push({ path: '/evaluations', query: { projectId: String(currentProject.value.id) } })
            return
          }
        }
      } catch (checkErr) {
        console.warn('No se pudo verificar el historial de asesorías:', checkErr)
      }
    }

    isSubmitting.value = true
    try {
      const payload = {
        status: statusForm.value.status,
        rejectionReason: statusForm.value.rejectionReason.trim(),
        documentType: statusForm.value.documentType,
      }
      await updateDocumentStatus(statusForm.value.id, payload)

      if (
        statusForm.value.status === 'approved' &&
        canAssignAdvisor.value &&
        currentProject.value &&
        selectedAdvisorId.value &&
        Number(selectedAdvisorId.value) !== Number(currentProject.value.advisorId)
      ) {
        try {
          await assignAdvisorToProject({
            advisorId: Number(selectedAdvisorId.value),
            projectId: currentProject.value.id,
            advisorType: 'internal',
          })
          const res = await fetchProjectById(currentProject.value.id)
          currentProject.value = res.data
          await loadCurrentAdvisorInfo()
        } catch (assignErr) {
          console.warn('Error al auto-asignar asesor desde modal de evaluación:', assignErr)
        }
      }

      showAlert('Estado del documento actualizado correctamente.', 'success')
      closeStatusModal()
      await loadDocuments()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al actualizar estado del documento.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  const handleDeleteDocument = guardMutation(async (doc: any) => {
    const ok = await confirm({
      title: 'Eliminar Documento',
      message: `¿Está seguro de eliminar el archivo "${doc.fileName}" del expediente? Esta acción no se puede deshacer.`,
      okText: 'Eliminar',
      cancelText: 'Cancelar',
    })
    if (!ok) return

    try {
      await deleteDocument(doc.id)
      showAlert('Documento eliminado del expediente.', 'warning')
      await loadDocuments()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al eliminar el documento.', 'danger')
    }
  })

  function handleOpenAudit(doc: any) {
    showAudit({
      title: `Auditoría — Documento #${doc.id}`,
      item: {
        ...doc,
        title: `${documentTypeLabels[doc.documentType] || doc.documentType} (${doc.fileName})`,
      },
    })
  }

  const canConvertToCarta = computed(() => {
    if (authStore.isReadOnly || authStore.hasRole('vinculacion')) return false
    return (
      authStore.isAdmin ||
      authStore.isCareerHead ||
      authStore.isCoordinator ||
      authStore.hasRole('admin', 'departmenthead', 'jefecarrera', 'careerhead', 'coordinator', 'coordinadora', 'academic')
    )
  })

  function canConvertThisDoc(doc: any): boolean {
    if (!canConvertToCarta.value || !doc) return false
    const t = (doc.documentType || '').toLowerCase()
    if (['carta_aceptacion', 'carta_aprobacion'].includes(t)) return false
    return !hasCartaAceptacion.value
  }

  const handleConvertToCarta = guardMutation(async (doc: any) => {
    if (!doc?.id) return
    const currentTypeName = documentTypeLabels[doc.documentType] || doc.documentType || 'documento'
    const ok = await confirm({
      title: 'Convertir a Carta de Aceptación',
      message: `¿Desea convertir este archivo ("${doc.fileName}", clasificado como ${currentTypeName}) en la Carta de Aceptación oficial del estudiante? Quedará validado como Carta de Aceptación oficial aprobada y habilitará el expediente.`,
      okText: 'Sí, Convertir a Carta',
      cancelText: 'Cancelar',
    })
    if (!ok) return

    isSubmitting.value = true
    try {
      await updateDocumentStatus(doc.id, {
        documentType: 'carta_aceptacion',
        status: 'approved',
        rejectionReason: '',
      })
      showAlert(`El documento "${doc.fileName}" ha sido convertido a Carta de Aceptación oficial (Aprobada).`, 'success')
      await loadDocuments()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al convertir el documento a Carta de Aceptación.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  return {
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
  }
}
