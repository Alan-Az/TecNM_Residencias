import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useAuthStore } from '@/modules/auth'
import { useConfirm } from '@/shared/composables/useConfirm'
import { useAudit } from '@/shared/composables/useAudit'
import { useGlobalSearch } from '@/shared/composables/useGlobalSearch'
import { useMutation } from '@/shared/composables/useMutation'
import { useTableSort } from '@/shared/composables/useTableSort'
import { resolveGlobalSearchIds } from '@/shared/api/globalSearch'
import {
  assignAdvisorToProject,
  deleteProject,
  downloadDocumentBlob,
  downloadProjectPdf as downloadProjectPdfApi,
  exportProjects,
  fetchAdvisorById,
  fetchAdvisorOptions,
  fetchAllCareers,
  fetchProjectById,
  fetchProjectDocuments,
  fetchProjects,
  updateProjectStatus,
  validateProjectAccreditation,
  viewDocumentBlob,
} from '../api/projectsApi'

export interface ProjectItem {
  id: number
  title?: string
  status?: string
  projectType?: string
  studentName?: string
  studentControlNumber?: string
  companyName?: string
  advisorId?: number | null
  advisorName?: string
  reviewComments?: string
  problemStatement?: string
  justification?: string
  generalObjective?: string
  objectives?: Array<string | { description?: string }>
  [key: string]: any
}

export interface ProjectDocItem {
  id: number
  fileName?: string
  documentType?: string
  status?: string
  uploadedAt?: string
  isActive?: boolean
  [key: string]: any
}

const DICTAMINABLE_STATUSES = [
  'pending', 'pendiente', 'under_review', 'underreview', 'proposed', 'propuesto', 'rejected', 'rechazado',
]
export const PRINTABLE_STATUSES = [
  'approved', 'aprobado', 'in_progress', 'inprogress', 'en_progreso', 'completed', 'completado',
]

const DEFAULT_CAREERS: Record<number, string> = {
  1: 'Ing. Informática',
  2: 'Ing. Industrial',
  3: 'Ing. Mecatrónica',
  4: 'Ing. en Energías Renovables',
  5: 'Ing. Electrónica',
  6: 'Ing. en Gestión Empresarial',
  7: 'Ing. Mecánica',
}

export function useProjectReview() {
  const { guardMutation, mutationPending } = useMutation()
  const authStore = useAuthStore()
  const { confirm } = useConfirm()
  const { showAudit } = useAudit()
  const { open: openSearch } = useGlobalSearch()

  const projects = ref<ProjectItem[]>([])
  const totalCount = ref(0)
  const totalPages = ref(0)
  const pageNumber = ref(1)
  const pageSize = ref(10)
  const statusFilter = ref('all')
  const includeInactive = ref(false)
  const includeCancelled = ref(false)
  const isLoading = ref(false)

  const { sortBy, sortDir, toggleSort, getSortIcon, isSortActive } = useTableSort(
    'CreatedAt',
    'desc',
    () => {
      pageNumber.value = 1
      loadProjects({ silent: true })
    }
  )

  const alertMessage = ref('')
  const alertType = ref('success')
  let alertTimer: ReturnType<typeof setTimeout> | undefined

  function showAlert(msg: string, type = 'success') {
    alertMessage.value = msg
    alertType.value = type
    clearTimeout(alertTimer)
    alertTimer = setTimeout(() => {
      alertMessage.value = ''
    }, 4500)
  }

  function formatTecNMDate(iso?: string | null) {
    if (!iso) return '—'
    const d = new Date(iso)
    if (Number.isNaN(d.getTime())) return '—'
    const MONTHS = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre']
    return `${String(d.getDate()).padStart(2, '0')}/${MONTHS[d.getMonth()]}/${d.getFullYear()}`
  }

  function isDictaminable(status?: string | null) {
    return DICTAMINABLE_STATUSES.includes((status || '').toLowerCase())
  }

  // Modal de Revisión y Dictamen
  const isReviewModalOpen = ref(false)
  const selectedProject = ref<ProjectItem | null>(null)
  const reviewComments = ref('')
  const selectedAdvisorId = ref<string | number>('')
  const initialReviewAdvisor = ref<Record<string, any> | null>(null)
  const currentAdvisorLoad = ref<number | null>(null)
  const selectedAdvisorCandidate = ref<Record<string, any> | null>(null)
  const accreditationDoc = ref<ProjectDocItem | null>(null)
  const accreditationDocs = ref<ProjectDocItem[]>([])
  const activeAccreditationDocId = ref<number | null>(null)
  const cartaAceptacionDoc = ref<ProjectDocItem | null>(null)
  const isPreviewModalOpen = ref(false)
  const previewDoc = ref<ProjectDocItem | null>(null)
  const previewObjectUrl = ref<string | null>(null)
  const isSubmitting = ref(false)

  const isCartaInlineVisible = ref(false)
  const inlineCartaUrl = ref<string | null>(null)
  const inlineCartaLoading = ref(false)
  const inlineCartaError = ref<string | null>(null)

  const isAccreditationInlineVisible = ref(false)
  const inlineAccreditationUrl = ref<string | null>(null)
  const inlineAccreditationLoading = ref(false)
  const inlineAccreditationError = ref<string | null>(null)

  function isAccreditation(project?: ProjectItem | null) {
    if (!project) return false
    const t = String(project.projectType || '').toLowerCase()
    if (t.includes('innovatec') || t.includes('hackatec') || t.startsWith('acreditacion')) return true
    if (accreditationDocs.value.length > 0) return true
    if (accreditationDoc.value) return true
    return false
  }

  function getAccreditationBadgeLabel(_project?: ProjectItem | null) {
    return 'InnovaTecNM Nacional'
  }

  function getActionLabel(project?: ProjectItem | null) {
    if (!project) return 'Ver Detalle'
    const st = (project.status || '').toLowerCase()
    if (isAccreditation(project)) {
      if (!authStore.isReadOnly && !authStore.hasRole('vinculacion') && isDictaminable(st)) {
        return 'Revisar Acreditación'
      }
    }
    if (!authStore.isReadOnly && !authStore.hasRole('vinculacion') && isDictaminable(st)) {
      return st === 'rejected' || st === 'rechazado' ? 'Revisar Correcciones' : 'Revisar y Dictaminar'
    }
    if (st === 'rejected' || st === 'rechazado') {
      return 'Ver Observaciones'
    }
    return 'Ver Detalle'
  }

  const canAssignAdvisor = computed(() => {
    if (authStore.isReadOnly) return false
    return (
      authStore.isAdmin ||
      authStore.isCareerHead ||
      authStore.hasRole('jefecarrera', 'careerhead', 'departmenthead', 'academic') ||
      authStore.hasPermission('projects.advisor.assign')
    )
  })

  const CAREERS = ref<Record<number, string>>({ ...DEFAULT_CAREERS })
  const selectedCareerFilter = ref('all')
  const selectedAdvisorFilter = ref('')
  const advisorsList = ref<Array<Record<string, any>>>([])
  const searchTerm = ref('')

  async function loadCareersCatalog() {
    try {
      const list: Array<{ id: number; name?: string }> = (await fetchAllCareers()) || []
      if (list.length > 0) {
        const map: Record<number, string> = {}
        list.forEach((c) => { map[c.id] = c.name || '' })
        CAREERS.value = map
      }
    } catch {}
  }

  async function loadAdvisorsCatalog() {
    try {
      advisorsList.value = (await fetchAdvisorOptions()) || []
    } catch {}
  }

  const isDisapproveModalOpen = ref(false)
  const disapproveTargetStatus = ref('rejected')
  const disapproveComments = ref('')
  const isDisapproving = ref(false)

  const hasAcceptanceOrAccreditationLetter = computed(() => {
    if (!selectedProject.value) return false
    if (isAccreditation(selectedProject.value)) {
      return Boolean(cartaAceptacionDoc.value || accreditationDocs.value.length > 0 || accreditationDoc.value)
    }
    return Boolean(cartaAceptacionDoc.value)
  })

  function openDisapproveDialog() {
    disapproveTargetStatus.value = 'rejected'
    disapproveComments.value = ''
    isDisapproveModalOpen.value = true
  }

  const handleConfirmDisapprove = guardMutation(async () => {
    if (!selectedProject.value) return
    if (!disapproveComments.value.trim()) {
      showAlert('Debe ingresar las observaciones o motivo de la desaprobación.', 'warning')
      return
    }

    isDisapproving.value = true
    try {
      await updateProjectStatus(selectedProject.value.id, {
        status: disapproveTargetStatus.value,
        comments: disapproveComments.value.trim(),
      })
      const statusText = disapproveTargetStatus.value === 'rejected'
        ? 'Solicitud de correcciones enviada'
        : 'Anteproyecto regresado a revisión'
      showAlert(`${statusText} exitosamente.`, 'success')
      isDisapproveModalOpen.value = false
      isReviewModalOpen.value = false
      loadProjects()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al desaprobar el anteproyecto.', 'danger')
    } finally {
      isDisapproving.value = false
    }
  })

  const filteredCareers = computed(() => {
    if (authStore.isCoordinator && authStore.userCareerIds.length > 0) {
      const res: Record<number, string> = {}
      authStore.userCareerIds.forEach((id) => {
        if (CAREERS.value[id]) res[id] = CAREERS.value[id]
      })
      return res
    }
    return CAREERS.value
  })

  const sortedProjects = computed(() => projects.value)

  function onSearchSubmit() {
    pageNumber.value = 1
    loadProjects()
  }

  async function loadProjects({ silent = false } = {}) {
    if (!silent) isLoading.value = true
    try {
      const matchedIds = await resolveGlobalSearchIds('PROJECTS', searchTerm.value, includeInactive.value ? 'all' : 'active')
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
        includeInactive: includeInactive.value,
        includeCancelled: includeCancelled.value,
        careerId: selectedCareerFilter.value !== 'all' && selectedCareerFilter.value !== 'my_advised'
          ? Number(selectedCareerFilter.value)
          : undefined,
        advisorId: selectedCareerFilter.value === 'my_advised'
          ? (authStore.userAdvisorId || undefined)
          : (selectedAdvisorFilter.value ? Number(selectedAdvisorFilter.value) : undefined),
      }

      const data = await fetchProjects(params)
      let items: ProjectItem[] = data.items || []
      if (authStore.isCareerHead) {
        items = items.filter((p) => String(p.status || '').toLowerCase() !== 'draft')
      }
      if (matchedIds) {
        items = items.filter((p) => matchedIds.has(Number(p.id)))
        projects.value = items
        totalCount.value = items.length
        totalPages.value = 1
      } else {
        projects.value = items
        totalCount.value = data.totalCount || 0
        totalPages.value = data.totalPages || 0
      }
    } catch (err: any) {
      if (!silent) {
        showAlert(err.response?.data?.message || 'Error al cargar lista de anteproyectos.', 'danger')
        projects.value = []
        totalCount.value = 0
        totalPages.value = 0
      }
    } finally {
      if (!silent) isLoading.value = false
    }
  }

  function handleOpenSearch() {
    openSearch({
      initialSource: 'PROJECTS',
      onSelect: (item: any) => {
        if (!item) return
        searchTerm.value = item.title || item.student_name || item.studentName || String(item.id || '')
        pageNumber.value = 1
        loadProjects()
      },
    })
  }

  async function openReviewModal(project: ProjectItem) {
    try {
      const data = await fetchProjectById(project.id)
      selectedProject.value = data
      reviewComments.value = data.reviewComments || ''
      selectedAdvisorId.value = data.advisorId || ''
      initialReviewAdvisor.value = data.advisorId ? { id: data.advisorId, fullName: data.advisorName } : null
      currentAdvisorLoad.value = null
      selectedAdvisorCandidate.value = null

      if (data.advisorId) {
        try {
          const adv = await fetchAdvisorById(data.advisorId)
          currentAdvisorLoad.value = adv?.assignedStudentsCount ?? null
          initialReviewAdvisor.value = {
            id: data.advisorId,
            fullName: data.advisorName,
            assignedStudentsCount: adv?.assignedStudentsCount,
          }
        } catch {
          initialReviewAdvisor.value = { id: data.advisorId, fullName: data.advisorName }
        }
      }
      cleanupInlineDocs()
      accreditationDoc.value = null
      accreditationDocs.value = []
      activeAccreditationDocId.value = null
      cartaAceptacionDoc.value = null

      try {
        const dRes = await fetchProjectDocuments(project.id, { pageSize: 50, _t: Date.now() })
        const docs: ProjectDocItem[] = dRes?.items || []
        accreditationDocs.value = docs.filter((d) =>
          ['constancia_acreditacion', 'acreditacion', 'diploma'].includes((d.documentType || '').toLowerCase()) ||
          (d.fileName || '').toLowerCase().includes('diploma') ||
          (d.fileName || '').toLowerCase().includes('constancia') ||
          (d.fileName || '').toLowerCase().includes('innovatec')
        )
        accreditationDoc.value = accreditationDocs.value[0] || null
        cartaAceptacionDoc.value =
          docs.find((d) => ['carta_aceptacion', 'carta_aprobacion'].includes((d.documentType || '').toLowerCase()) && d.isActive) || null
      } catch {}

      isReviewModalOpen.value = true
    } catch {
      showAlert('Error al cargar datos del anteproyecto.', 'danger')
    }
  }

  function cleanupInlineDocs() {
    isCartaInlineVisible.value = false
    inlineCartaLoading.value = false
    inlineCartaError.value = null
    if (inlineCartaUrl.value) {
      window.URL.revokeObjectURL(inlineCartaUrl.value)
      inlineCartaUrl.value = null
    }

    isAccreditationInlineVisible.value = false
    inlineAccreditationLoading.value = false
    inlineAccreditationError.value = null
    activeAccreditationDocId.value = null
    if (inlineAccreditationUrl.value) {
      window.URL.revokeObjectURL(inlineAccreditationUrl.value)
      inlineAccreditationUrl.value = null
    }
  }

  function closeDetailModal() {
    isReviewModalOpen.value = false
    cleanupInlineDocs()
  }

  function getDocMimeType(fileName?: string) {
    const lower = (fileName || '').toLowerCase()
    if (lower.endsWith('.png')) return 'image/png'
    if (lower.endsWith('.jpg') || lower.endsWith('.jpeg')) return 'image/jpeg'
    return 'application/pdf'
  }

  async function toggleInlineCarta() {
    if (isCartaInlineVisible.value) {
      isCartaInlineVisible.value = false
      if (inlineCartaUrl.value) {
        window.URL.revokeObjectURL(inlineCartaUrl.value)
        inlineCartaUrl.value = null
      }
      return
    }
    if (!cartaAceptacionDoc.value?.id) return

    isCartaInlineVisible.value = true
    inlineCartaLoading.value = true
    inlineCartaError.value = null
    if (inlineCartaUrl.value) {
      window.URL.revokeObjectURL(inlineCartaUrl.value)
      inlineCartaUrl.value = null
    }
    try {
      const res = await viewDocumentBlob(cartaAceptacionDoc.value.id)
      const blob = new Blob([res.data], { type: getDocMimeType(cartaAceptacionDoc.value.fileName) })
      inlineCartaUrl.value = window.URL.createObjectURL(blob)
    } catch (err) {
      console.error('Error al cargar carta de aceptación inline:', err)
      inlineCartaError.value = 'No se pudo visualizar el documento directamente en pantalla. Por favor utilice el botón Descargar.'
    } finally {
      inlineCartaLoading.value = false
    }
  }

  async function toggleInlineAccreditation(doc: ProjectDocItem | null = null) {
    const targetDoc = doc || accreditationDoc.value
    if (!targetDoc?.id) return

    if (isAccreditationInlineVisible.value && activeAccreditationDocId.value === targetDoc.id) {
      isAccreditationInlineVisible.value = false
      activeAccreditationDocId.value = null
      if (inlineAccreditationUrl.value) {
        window.URL.revokeObjectURL(inlineAccreditationUrl.value)
        inlineAccreditationUrl.value = null
      }
      return
    }

    activeAccreditationDocId.value = targetDoc.id
    isAccreditationInlineVisible.value = true
    inlineAccreditationLoading.value = true
    inlineAccreditationError.value = null
    if (inlineAccreditationUrl.value) {
      window.URL.revokeObjectURL(inlineAccreditationUrl.value)
      inlineAccreditationUrl.value = null
    }
    try {
      const res = await viewDocumentBlob(targetDoc.id)
      const blob = new Blob([res.data], { type: getDocMimeType(targetDoc.fileName) })
      inlineAccreditationUrl.value = window.URL.createObjectURL(blob)
    } catch (err) {
      console.error('Error al cargar diploma/constancia inline:', err)
      inlineAccreditationError.value = 'No se pudo visualizar el diploma directamente en pantalla. Por favor utilice el botón Descargar.'
    } finally {
      inlineAccreditationLoading.value = false
    }
  }

  function closePreviewModal() {
    isPreviewModalOpen.value = false
    if (previewObjectUrl.value) {
      window.URL.revokeObjectURL(previewObjectUrl.value)
      previewObjectUrl.value = null
    }
    previewDoc.value = null
  }

  onUnmounted(() => {
    cleanupInlineDocs()
    closePreviewModal()
  })

  async function downloadDoc(doc: ProjectDocItem, defaultFileName: string) {
    if (!doc?.id) return
    try {
      const res = await downloadDocumentBlob(doc.id)
      const url = window.URL.createObjectURL(new Blob([res.data]))
      const link = document.createElement('a')
      link.href = url
      link.setAttribute('download', doc.fileName || defaultFileName)
      document.body.appendChild(link)
      link.click()
      link.remove()
      window.URL.revokeObjectURL(url)
    } catch {
      showAlert('Error al descargar el documento.', 'danger')
    }
  }

  const handleValidateAccreditation = guardMutation(async (approved: boolean, denied = false) => {
    if (!selectedProject.value) return
    if (!approved && !reviewComments.value.trim()) {
      showAlert(
        denied
          ? 'Debe ingresar el motivo de la denegación en las observaciones.'
          : 'Debe ingresar las observaciones de calidad o formato antes de regresar la constancia.',
        'warning'
      )
      return
    }

    const title = approved
      ? 'Validar Constancia y Aprobar Anteproyecto'
      : denied
        ? 'Denegar Acreditación por InnovaTecNM'
        : 'Regresar con Observaciones'

    const message = approved
      ? `¿Está seguro de validar la constancia de "${selectedProject.value.studentName}"? El anteproyecto quedará aprobado para asignación de asesor académico e inicio de residencia activa.`
      : denied
        ? `¿Está seguro de denegar la solicitud de acreditación de "${selectedProject.value.studentName}"? Al denegarla, se reactivarán sus opciones para registrar anteproyecto ordinario.`
        : '¿Está seguro de regresar la constancia al estudiante con las observaciones de calidad/formato indicadas?'

    const okText = approved
      ? 'Validar y Aprobar Anteproyecto'
      : denied
        ? 'Confirmar Denegación'
        : 'Regresar con Observaciones'

    const confirmed = await confirm({ title, message, okText, cancelText: 'Cancelar' })
    if (!confirmed) return

    isSubmitting.value = true
    try {
      if (approved && selectedAdvisorId.value && Number(selectedAdvisorId.value) !== Number(selectedProject.value.advisorId)) {
        try {
          await assignAdvisorToProject({
            advisorId: Number(selectedAdvisorId.value),
            projectId: selectedProject.value.id,
            advisorType: 'internal',
          })
        } catch {}
      }

      await validateProjectAccreditation(selectedProject.value.id, {
        approved,
        denied,
        observations: reviewComments.value.trim() || undefined,
        advisorId: selectedAdvisorId.value ? Number(selectedAdvisorId.value) : undefined,
      })
      showAlert(
        approved
          ? '¡Constancia VALIDADA! Anteproyecto aprobado con asesor asignado y seguimiento de formatos.'
          : denied
            ? 'Acreditación DENEGADA. Se reactivaron automáticamente las secciones ordinarias del estudiante.'
            : 'Observaciones enviadas al estudiante. Podrá re-enviar su constancia corregida.',
        approved ? 'success' : denied ? 'danger' : 'warning'
      )
      isReviewModalOpen.value = false
      loadProjects()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al dictaminar la acreditación.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  const handleAssignAdvisor = guardMutation(async () => {
    if (!selectedProject.value || !selectedAdvisorId.value) return
    isSubmitting.value = true
    try {
      await assignAdvisorToProject({
        advisorId: Number(selectedAdvisorId.value),
        projectId: selectedProject.value.id,
        advisorType: 'internal',
      })
      const updated = await fetchProjectById(selectedProject.value.id)
      selectedProject.value = updated
      selectedAdvisorCandidate.value = null
      if (updated.advisorId) {
        try {
          const adv = await fetchAdvisorById(updated.advisorId)
          currentAdvisorLoad.value = adv?.assignedStudentsCount ?? null
          initialReviewAdvisor.value = {
            id: updated.advisorId,
            fullName: updated.advisorName,
            assignedStudentsCount: adv?.assignedStudentsCount,
          }
        } catch {
          currentAdvisorLoad.value = null
          initialReviewAdvisor.value = { id: updated.advisorId, fullName: updated.advisorName }
        }
      } else {
        currentAdvisorLoad.value = null
        initialReviewAdvisor.value = null
      }
      showAlert('Asesor asignado al anteproyecto exitosamente.', 'success')
      loadProjects({ silent: true })
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al asignar el asesor.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  const handleApprove = guardMutation(async () => {
    if (!selectedProject.value) return
    if (!hasAcceptanceOrAccreditationLetter.value) {
      showAlert('No se puede emitir dictamen de Aprobado sin contar con la Carta de Aceptación oficial (o constancia de acreditación en proyectos especiales).', 'warning')
      return
    }

    const confirmed = await confirm({
      title: 'Dictamen Aprobado',
      message: `¿Está seguro de emitir dictamen de APROBADO para el anteproyecto "${selectedProject.value.title}"?`,
      okText: 'Aprobar Anteproyecto',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    isSubmitting.value = true
    try {
      if (selectedAdvisorId.value && Number(selectedAdvisorId.value) !== Number(selectedProject.value.advisorId)) {
        try {
          await assignAdvisorToProject({
            advisorId: Number(selectedAdvisorId.value),
            projectId: selectedProject.value.id,
            advisorType: 'internal',
          })
        } catch {}
      }

      await updateProjectStatus(selectedProject.value.id, {
        status: 'approved',
        comments: reviewComments.value.trim() || undefined,
      })
      showAlert('Anteproyecto APROBADO exitosamente.', 'success')
      isReviewModalOpen.value = false
      loadProjects()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al emitir el dictamen.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  const handleReject = guardMutation(async () => {
    if (!selectedProject.value) return
    if (!reviewComments.value.trim()) {
      showAlert('Debe ingresar los comentarios u observaciones para solicitar correcciones.', 'warning')
      return
    }

    const confirmed = await confirm({
      title: 'Solicitar Correcciones',
      message: '¿Desea solicitar correcciones al residente con las observaciones ingresadas?',
      okText: 'Solicitar Correcciones',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    isSubmitting.value = true
    try {
      await updateProjectStatus(selectedProject.value.id, {
        status: 'rejected',
        comments: reviewComments.value.trim(),
      })
      showAlert('Se han solicitado correcciones al residente.', 'warning')
      isReviewModalOpen.value = false
      loadProjects()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al actualizar el estado.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  const handleSoftDelete = guardMutation(async () => {
    if (!selectedProject.value) return
    const confirmed = await confirm({
      title: 'Eliminar Anteproyecto',
      message: `¿Está seguro de dar de baja lógica este anteproyecto (${selectedProject.value.title})?`,
      okText: 'Eliminar',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    isSubmitting.value = true
    try {
      await deleteProject(selectedProject.value.id)
      showAlert('Anteproyecto eliminado correctamente.', 'success')
      isReviewModalOpen.value = false
      loadProjects()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al eliminar anteproyecto.', 'danger')
    } finally {
      isSubmitting.value = false
    }
  })

  async function downloadProjectPdf(project: ProjectItem) {
    if (!project) return
    try {
      const res = await downloadProjectPdfApi(project.id)
      const blob = new Blob([res.data], { type: 'application/pdf' })
      const url = window.URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `anteproyecto_${project.id}.pdf`
      document.body.appendChild(link)
      link.click()
      document.body.removeChild(link)
      window.URL.revokeObjectURL(url)
    } catch {
      showAlert('Error al descargar el PDF del anteproyecto.', 'danger')
    }
  }

  function handleAudit(project: ProjectItem) {
    showAudit({
      title: `Auditoría — Anteproyecto #${project.id}`,
      item: project,
    })
  }

  async function handleExportPdf() {
    try {
      const params = {
        status: statusFilter.value !== 'all' ? statusFilter.value : undefined,
        sortBy: sortBy.value,
        sortDir: sortDir.value,
        includeInactive: includeInactive.value,
        includeCancelled: includeCancelled.value,
        careerId: selectedCareerFilter.value !== 'all' && selectedCareerFilter.value !== 'my_advised'
          ? Number(selectedCareerFilter.value)
          : undefined,
        advisorId: selectedCareerFilter.value === 'my_advised'
          ? (authStore.userAdvisorId || undefined)
          : (selectedAdvisorFilter.value ? Number(selectedAdvisorFilter.value) : undefined),
      }
      const res = await exportProjects(params)
      const blob = new Blob([res.data], { type: 'application/pdf' })
      const url = window.URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = 'anteproyectos_tecnm.pdf'
      document.body.appendChild(link)
      link.click()
      document.body.removeChild(link)
      window.URL.revokeObjectURL(url)
    } catch {
      showAlert('Error al exportar el reporte PDF.', 'danger')
    }
  }

  onMounted(() => {
    loadCareersCatalog()
    loadAdvisorsCatalog()
    loadProjects()
  })

  return {
    authStore,
    mutationPending,
    projects,
    sortedProjects,
    totalCount,
    totalPages,
    pageNumber,
    pageSize,
    statusFilter,
    sortBy,
    sortDir,
    toggleSort,
    getSortIcon,
    isSortActive,
    handleSort: toggleSort,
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
    accreditationDoc,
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
    handleExportPdf,
  }
}
