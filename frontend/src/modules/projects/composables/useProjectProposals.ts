import { computed, onMounted, ref } from 'vue'
import { useAuthStore } from '@/modules/auth'
import { useConfirm } from '@/shared/composables/useConfirm'
import { useAudit } from '@/shared/composables/useAudit'
import { useGlobalSearch } from '@/shared/composables/useGlobalSearch'
import { useMutation } from '@/shared/composables/useMutation'
import { resolveGlobalSearchIds } from '@/shared/api/globalSearch'
import {
  activateProject,
  cancelProject,
  createProject,
  deleteProject,
  downloadDocumentBlob,
  downloadProjectPdf,
  fetchAdvisorOptions,
  fetchAllCareers,
  fetchCurrentStudentMe,
  fetchProjectById,
  fetchProjectDocuments,
  fetchProjects,
  submitProject,
  updateProject,
  updateProjectStatus,
} from '../api/projectsApi'

export interface ProposalItem {
  id: number
  title?: string
  projectTitle?: string
  projectType?: string
  status?: string
  isActive?: boolean
  studentId?: number | null
  studentName?: string
  studentControlNumber?: string
  companyId?: number | null
  companyName?: string
  advisorId?: number | null
  advisorName?: string
  reviewComments?: string
  problemStatement?: string
  justification?: string
  generalObjective?: string
  objectives?: Array<string | { description?: string; Description?: string }>
  createdAt?: string
  [key: string]: any
}

export interface ProposalFormState {
  studentId: string | number
  companyId: string | number
  advisorId: string | number
  title: string
  projectType: string
  problemStatement: string
  justification: string
  generalObjective: string
  objectives: string[]
}

export const DRAFT_STATUSES = ['draft', 'borrador', 'rejected', 'correcciones requeridas']
export const PRINTABLE_STATUSES = ['approved', 'aprobado', 'in_progress', 'inprogress', 'en_progreso', 'completed', 'completado']
const ACTIVE_STATUSES = ['draft', 'borrador', 'pending', 'pendiente', 'proposed', 'under_review', 'in_review', 'en revision', 'revision', 'approved', 'aprobado', 'in_progress', 'inprogress', 'en_progreso']
const CANCELLABLE_STUDENT_STATUSES = ['draft', 'borrador', 'pending', 'pendiente', 'proposed', 'under_review', 'in_review', 'en revision', 'revision', 'rejected', 'correcciones requeridas']

export function normStatus(st?: string | null) {
  return String(st || '').toLowerCase().replace(/_/g, '').trim()
}

export function isRejectedStatus(status?: string | null) {
  const s = normStatus(status)
  return ['rejected', 'rechazado', 'correcciones', 'correccionesrequeridas', 'conobservaciones'].includes(s)
}

export function isAccreditationType(p?: ProposalItem | null) {
  if (!p) return false
  const t = normStatus(p.projectType)
  const title = normStatus(p.title || p.projectTitle)
  return (
    t.includes('innovatec') ||
    t.includes('hackatec') ||
    t.startsWith('acreditacion') ||
    title.includes('innovatec') ||
    title.includes('hackatec')
  )
}

export function useProjectProposals() {
  const { guardMutation, mutationPending } = useMutation()
  const authStore = useAuthStore()
  const { confirm } = useConfirm()
  const { showAudit } = useAudit()
  const { open: openSearch } = useGlobalSearch()

  const proposals = ref<ProposalItem[]>([])
  const searchTerm = ref('')
  const statusFilter = ref('all')
  const includeInactive = ref(false)
  const includeCancelled = ref(false)
  const isLoading = ref(false)
  const isSubmitting = ref(false)

  const selectedCareerFilter = ref(
    authStore.isCareerHead && authStore.userCareerId
      ? String(authStore.userCareerId)
      : 'all'
  )
  const selectedAdvisorFilter = ref('all')
  const careersList = ref<Array<{ id: number; name?: string }>>([])
  const advisorsList = ref<Array<Record<string, any>>>([])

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

  const pageNumber = ref(1)
  const pageSize = ref(10)
  const totalCount = ref(0)
  const totalPages = ref(0)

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

  const isModalOpen = ref(false)
  const isEditMode = ref(false)
  const editingProposalId = ref<number | null>(null)
  const formError = ref('')

  const isDetailOpen = ref(false)
  const selectedProject = ref<ProposalItem | null>(null)
  const accreditationDoc = ref<Record<string, any> | null>(null)
  const cartaAceptacionDoc = ref<Record<string, any> | null>(null)

  const initialStudent = ref<Record<string, any> | null>(null)
  const initialCompany = ref<Record<string, any> | null>(null)
  const initialAdvisor = ref<Record<string, any> | null>(null)

  const form = ref<ProposalFormState>({
    studentId: '',
    companyId: '',
    advisorId: '',
    title: '',
    projectType: '',
    problemStatement: '',
    justification: '',
    generalObjective: '',
    objectives: [''],
  })

  const isStaff = computed(() => {
    return (
      authStore.isAdmin ||
      authStore.isCareerHead ||
      authStore.isCoordinator ||
      authStore.hasRole(
        'departmenthead', 'advisor', 'vinculacion', 'director',
        'academic', 'academico', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'
      ) ||
      (authStore.currentRole !== 'student' && !authStore.hasRole('student'))
    )
  })

  function canCancelProposal(proposal?: ProposalItem | null) {
    if (!proposal || authStore.isReadOnly || authStore.hasRole('vinculacion')) return false
    const st = normStatus(proposal.status)
    if (!proposal.isActive || ['cancelled', 'cancelado', 'completed', 'completado'].includes(st)) return false
    if (isStaff.value) return true
    return CANCELLABLE_STUDENT_STATUSES.some((s) => normStatus(s) === st)
  }

  const studentProfile = ref<Record<string, any> | null>(null)

  const assignedAdvisorName = computed(() => {
    if (initialAdvisor.value?.fullName) return initialAdvisor.value.fullName
    if (studentProfile.value?.advisorName) return studentProfile.value.advisorName
    return ''
  })

  const hasAdvisor = computed(() => {
    if (isStaff.value) return true
    return !!(studentProfile.value && studentProfile.value.advisorId)
  })

  const activeProposal = computed(() => {
    if (isStaff.value) return null
    return proposals.value.find((p) => {
      const st = normStatus(p.status)
      return (
        ACTIVE_STATUSES.some((s) => normStatus(s) === st) &&
        p.isActive !== false &&
        !['cancelled', 'cancelado'].includes(st)
      )
    })
  })

  const latestAccreditationProject = computed(() => {
    if (isStaff.value) return null
    return proposals.value.find((p) => isAccreditationType(p))
  })

  const isAccreditationActive = computed(() => {
    if (!latestAccreditationProject.value || isStaff.value) return false
    const st = normStatus(latestAccreditationProject.value.status)
    return (
      latestAccreditationProject.value.isActive !== false &&
      !['rejected', 'rechazado', 'cancelled', 'cancelado'].includes(st)
    )
  })

  const isAccreditationUnderReview = computed(() => {
    if (!latestAccreditationProject.value || isStaff.value) return false
    const st = normStatus(latestAccreditationProject.value.status)
    return (
      ['underreview', 'pending', 'proposed', 'revision', 'enrevision'].includes(st) &&
      !latestAccreditationProject.value.reviewComments
    )
  })

  const isAccreditationReturned = computed(() => {
    if (!latestAccreditationProject.value || isStaff.value) return false
    const st = normStatus(latestAccreditationProject.value.status)
    return (
      (st === 'draft' || st === 'rejected' || st === 'correccionesrequeridas') &&
      !!latestAccreditationProject.value.reviewComments
    )
  })

  const isAccreditationCompleted = computed(() => {
    if (!latestAccreditationProject.value || isStaff.value) return false
    const st = normStatus(latestAccreditationProject.value.status)
    return st === 'completed' || st === 'completado'
  })

  const isAccreditationDenied = computed(() => {
    if (!latestAccreditationProject.value || isStaff.value) return false
    const st = normStatus(latestAccreditationProject.value.status)
    return (
      (st === 'rejected' || st === 'rechazado' || st === 'cancelled' || st === 'cancelado') &&
      !latestAccreditationProject.value.reviewComments
    )
  })

  const canCreateProposal = computed(() => {
    if (authStore.isReadOnly || authStore.hasRole('vinculacion')) return false
    if (isStaff.value) return true
    if (isAccreditationActive.value) return false
    return !activeProposal.value
  })

  async function loadStudentProposals() {
    isLoading.value = true
    try {
      if (authStore.hasRole('student') && !isStaff.value) {
        try {
          studentProfile.value = await fetchCurrentStudentMe()
        } catch {
          studentProfile.value = null
        }
      }

      const matchedIds = await resolveGlobalSearchIds('PROJECTS', searchTerm.value, includeInactive.value ? 'all' : 'active')
      if (matchedIds && matchedIds.size === 0) {
        proposals.value = []
        totalCount.value = 0
        totalPages.value = 1
        return
      }
      const params: Record<string, unknown> = {
        pageNumber: matchedIds ? 1 : pageNumber.value,
        pageSize: matchedIds ? 200 : pageSize.value,
        includeInactive: includeInactive.value,
        includeCancelled: includeCancelled.value,
      }
      if (statusFilter.value && statusFilter.value !== 'all') {
        params.status = statusFilter.value
      }
      if (isStaff.value && selectedCareerFilter.value !== 'all') {
        params.careerId = Number(selectedCareerFilter.value)
      }
      if (isStaff.value && selectedAdvisorFilter.value !== 'all') {
        params.advisorId = Number(selectedAdvisorFilter.value)
      }
      const data = await fetchProjects(params)
      let list: ProposalItem[] = Array.isArray(data) ? data : (data.items || [])
      if (matchedIds) {
        list = list.filter((p) => matchedIds.has(Number(p.id)))
        proposals.value = list
        totalCount.value = list.length
        totalPages.value = 1
      } else {
        proposals.value = list
        totalCount.value = data.totalCount || proposals.value.length
        totalPages.value = data.totalPages || Math.ceil(totalCount.value / pageSize.value) || 1
      }
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al cargar anteproyectos.', 'danger')
      proposals.value = []
    } finally {
      isLoading.value = false
    }
  }

  function addObjective() {
    form.value.objectives.push('')
  }

  function removeObjective(index: number) {
    if (form.value.objectives.length > 1) {
      form.value.objectives.splice(index, 1)
    } else {
      showAlert('Debe ingresar al menos un objetivo específico.', 'warning')
    }
  }

  function openCreateModal() {
    if (authStore.isReadOnly) return
    isEditMode.value = false
    editingProposalId.value = null
    initialStudent.value = null
    initialCompany.value = null
    initialAdvisor.value = studentProfile.value?.advisorId
      ? { id: studentProfile.value.advisorId, fullName: studentProfile.value.advisorName }
      : null
    form.value = {
      studentId: studentProfile.value?.id || '',
      companyId: '',
      advisorId: studentProfile.value?.advisorId || '',
      title: '',
      projectType: '',
      problemStatement: '',
      justification: '',
      generalObjective: '',
      objectives: [''],
    }
    formError.value = ''
    isModalOpen.value = true
  }

  async function openEditModal(proposal: ProposalItem) {
    if (authStore.isReadOnly) {
      showAlert('El rol de supervisión no cuenta con permisos de edición.', 'warning')
      return
    }
    try {
      const p = await fetchProjectById(proposal.id)
      const st = (p.status || '').toLowerCase()
      const editable = isStaff.value ? !['completed', 'cancelled'].includes(st) : DRAFT_STATUSES.includes(st)

      if (!editable) {
        showAlert(
          isStaff.value
            ? 'No se puede editar un anteproyecto completado o cancelado.'
            : 'Solo puedes editar anteproyectos en estado de borrador o devueltos con correcciones.',
          'warning'
        )
        return
      }

      isEditMode.value = true
      editingProposalId.value = p.id
      initialStudent.value = p.studentId ? { id: p.studentId, fullName: p.studentName, controlNumber: p.studentControlNumber } : null
      initialCompany.value = p.companyId ? { id: p.companyId, name: p.companyName } : null
      initialAdvisor.value = p.advisorId ? { id: p.advisorId, fullName: p.advisorName } : null

      form.value = {
        studentId: p.studentId || '',
        companyId: p.companyId || '',
        advisorId: p.advisorId || '',
        title: p.title || '',
        projectType: p.projectType || '',
        problemStatement: p.problemStatement || '',
        justification: p.justification || '',
        generalObjective: p.generalObjective || '',
        objectives: (p.objectives && p.objectives.length > 0)
          ? (() => {
              const mapped = p.objectives.map((o: any) => (typeof o === 'string' ? o : (o.description || o.Description || '')).trim()).filter(Boolean)
              return mapped.length > 0 ? mapped : ['']
            })()
          : [''],
      }
      formError.value = ''
      isModalOpen.value = true
    } catch {
      showAlert('No se pudieron cargar los datos del anteproyecto.', 'danger')
    }
  }

  async function openDetailModal(proposal: { id: number }) {
    try {
      selectedProject.value = await fetchProjectById(proposal.id)
      accreditationDoc.value = null
      cartaAceptacionDoc.value = null

      try {
        const dRes = await fetchProjectDocuments(proposal.id, { pageSize: 50, _t: Date.now() })
        const docs: Array<Record<string, any>> = Array.isArray(dRes) ? dRes : dRes?.items || []
        accreditationDoc.value =
          docs.find((d) => {
            const dt = normStatus(d.documentType)
            const fn = String(d.fileName || '').toLowerCase()
            return (
              dt.includes('constancia') ||
              dt.includes('acreditacion') ||
              dt.includes('diploma') ||
              dt.includes('innovatec') ||
              fn.includes('diploma') ||
              fn.includes('constancia') ||
              fn.includes('innovatec')
            )
          }) || null
        cartaAceptacionDoc.value =
          docs.find((d) => {
            const dt = normStatus(d.documentType)
            const fn = String(d.fileName || '').toLowerCase()
            return (
              (dt.includes('cartaaceptacion') ||
                dt.includes('cartaaprobacion') ||
                dt === 'carta' ||
                fn.includes('carta')) &&
              d.isActive !== false
            )
          }) || null
      } catch (docErr) {
        console.warn('No se pudieron consultar documentos del anteproyecto:', docErr)
      }

      isDetailOpen.value = true
    } catch {
      showAlert('No se pudieron cargar los detalles del anteproyecto.', 'danger')
    }
  }

  async function downloadDoc(doc: Record<string, any>, defaultFileName: string) {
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

  async function downloadAccreditationDoc() {
    if (!accreditationDoc.value) return
    await downloadDoc(accreditationDoc.value, 'Constancia_InnovaTecNM.pdf')
  }

  const handleProposalSubmit = guardMutation(async () => {
    if (authStore.isReadOnly) return
    formError.value = ''

    if (!form.value.companyId) {
      formError.value = 'Seleccione la empresa receptora vinculada.'
      return
    }
    if (isStaff.value && !authStore.hasRole('student') && !form.value.studentId) {
      formError.value = 'Seleccione el estudiante destinatario.'
      return
    }
    if (!form.value.title.trim()) {
      formError.value = 'Ingrese el título del proyecto.'
      return
    }
    if (!form.value.problemStatement.trim()) {
      formError.value = 'Ingrese el planteamiento del problema.'
      return
    }
    if (!form.value.justification.trim()) {
      formError.value = 'Ingrese la justificación del proyecto.'
      return
    }
    if (!form.value.generalObjective.trim()) {
      formError.value = 'Ingrese el objetivo general.'
      return
    }

    const validObjs = form.value.objectives.map((o) => o.trim()).filter(Boolean)
    if (validObjs.length === 0) {
      formError.value = 'Debe ingresar al menos un objetivo específico.'
      return
    }

    isSubmitting.value = true
    const payload = {
      studentId: form.value.studentId ? Number(form.value.studentId) : undefined,
      companyId: Number(form.value.companyId),
      advisorId: form.value.advisorId ? Number(form.value.advisorId) : undefined,
      title: form.value.title.trim(),
      projectType: form.value.projectType.trim() || undefined,
      problemStatement: form.value.problemStatement.trim(),
      justification: form.value.justification.trim(),
      generalObjective: form.value.generalObjective.trim(),
      specificObjectives: validObjs,
      objectives: validObjs,
    }

    try {
      if (isEditMode.value && editingProposalId.value != null) {
        await updateProject(editingProposalId.value, payload)
        const prevProject = proposals.value.find((p) => p.id === editingProposalId.value)
        const prevStatus = String(prevProject?.status || '').toLowerCase()
        if (['rejected', 'rechazado', 'correcciones requeridas'].includes(prevStatus)) {
          try {
            await submitProject(editingProposalId.value)
            showAlert('Correcciones guardadas y anteproyecto enviado a revisión para nuevo dictamen.', 'success')
          } catch {
            showAlert('Anteproyecto actualizado. Envíalo a revisión para que la Academia proceda con el dictamen.', 'info')
          }
        } else {
          showAlert('Anteproyecto actualizado exitosamente.', 'success')
        }
      } else {
        await createProject(payload)
        showAlert('Solicitud de anteproyecto registrada como borrador.', 'success')
      }
      isModalOpen.value = false
      loadStudentProposals()
    } catch (err: any) {
      formError.value =
        err.response?.data?.message ||
        'Error al registrar el anteproyecto. Verifique los campos obligatorios.'
    } finally {
      isSubmitting.value = false
    }
  })

  const submitProposal = guardMutation(async (proposal: ProposalItem) => {
    if (authStore.isReadOnly) return
    const isRejected = isRejectedStatus(proposal.status)
    const confirmed = await confirm({
      title: isRejected ? 'Atención de Observaciones' : 'Enviar a Revisión',
      message: isRejected
        ? `¿Confirmas que ya has atendido las observaciones del anteproyecto "${proposal.title}" y deseas enviarlo nuevamente a revisión?`
        : `¿Desea enviar a revisión el anteproyecto "${proposal.title}"? Una vez enviado, la División Académica procederá con su dictamen.`,
      okText: isRejected ? 'Ya atendí las observaciones' : 'Enviar a Revisión',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    try {
      await submitProject(proposal.id)
      showAlert(
        isRejected
          ? 'Observaciones atendidas exitosamente. El anteproyecto ha sido enviado nuevamente a revisión.'
          : 'Anteproyecto enviado a revisión exitosamente.',
        'success'
      )
      if (isDetailOpen.value && selectedProject.value?.id === proposal.id) {
        selectedProject.value.status = 'under_review'
      }
      loadStudentProposals()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al enviar a revisión.', 'danger')
    }
  })

  const cancelProposal = guardMutation(async (proposal: ProposalItem) => {
    if (authStore.isReadOnly) return
    const confirmed = await confirm({
      title: 'Cancelar Solicitud de Anteproyecto',
      message: `¿Está seguro de cancelar el anteproyecto "${proposal.title}"? Esto liberará tu registro para presentar una nueva propuesta o tramitar por InnovaTecNM.`,
      okText: 'Cancelar Anteproyecto',
      cancelText: 'Volver',
    })
    if (!confirmed) return

    try {
      await cancelProject(proposal.id)
      showAlert('Solicitud de anteproyecto cancelada correctamente.', 'success')
      if (isDetailOpen.value && selectedProject.value?.id === proposal.id) {
        selectedProject.value.status = 'cancelled'
      }
      loadStudentProposals()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al cancelar anteproyecto.', 'danger')
    }
  })

  const reactivateProposal = guardMutation(async (proposal: ProposalItem) => {
    if (!authStore.isAdmin) return
    const confirmed = await confirm({
      title: 'Reactivar Anteproyecto',
      message: `¿Está seguro de reactivar el anteproyecto "${proposal.title}" (#${proposal.id})? Pasará a estado de revisión.`,
      okText: 'Reactivar',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    try {
      await activateProject(proposal.id)
      showAlert('Anteproyecto reactivado correctamente.', 'success')
      if (isDetailOpen.value && selectedProject.value?.id === proposal.id) {
        selectedProject.value.status = 'under_review'
        selectedProject.value.isActive = true
      }
      loadStudentProposals()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al reactivar anteproyecto.', 'danger')
    }
  })

  const isChangeStatusModalOpen = ref(false)
  const projectToChangeStatus = ref<ProposalItem | null>(null)
  const changeStatusTarget = ref('under_review')
  const changeStatusComments = ref('')
  const isChangingStatus = ref(false)

  function openChangeStatusDialog(proposal: ProposalItem) {
    projectToChangeStatus.value = proposal
    changeStatusTarget.value = 'under_review'
    changeStatusComments.value = ''
    isChangeStatusModalOpen.value = true
  }

  const handleConfirmChangeStatus = guardMutation(async () => {
    if (!projectToChangeStatus.value) return
    if (changeStatusTarget.value === 'rejected' && !changeStatusComments.value.trim()) {
      showAlert('Debe ingresar las observaciones requeridas para el alumno.', 'warning')
      return
    }

    isChangingStatus.value = true
    try {
      await updateProjectStatus(projectToChangeStatus.value.id, {
        status: changeStatusTarget.value,
        comments: changeStatusComments.value.trim() || undefined,
      })
      const isUnderReview = changeStatusTarget.value === 'under_review'
      showAlert(
        isUnderReview
          ? 'Anteproyecto regresado a revisión exitosamente. No se requiere reenvío del alumno.'
          : 'Observaciones registradas exitosamente. El anteproyecto queda en espera de que el alumno las atienda.',
        'success'
      )
      if (isDetailOpen.value && selectedProject.value?.id === projectToChangeStatus.value.id) {
        selectedProject.value.status = changeStatusTarget.value
        if (changeStatusComments.value.trim()) {
          selectedProject.value.reviewComments = changeStatusComments.value.trim()
        }
      }
      isChangeStatusModalOpen.value = false
      loadStudentProposals()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al modificar el estado del anteproyecto.', 'danger')
    } finally {
      isChangingStatus.value = false
    }
  })

  const deleteProposal = guardMutation(async (proposal: ProposalItem) => {
    if (!authStore.isAdmin) return
    const confirmed = await confirm({
      title: 'Eliminar Anteproyecto',
      message: `¿Está seguro de eliminar el anteproyecto "${proposal.title}" (#${proposal.id})? Esto reiniciará el proceso del alumno para que pueda registrar una nueva propuesta o tramitar por InnovaTecNM.`,
      okText: 'Eliminar Anteproyecto',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    try {
      await deleteProject(proposal.id)
      showAlert('Anteproyecto eliminado correctamente. Proceso del alumno reiniciado.', 'success')
      if (isDetailOpen.value && selectedProject.value?.id === proposal.id) {
        isDetailOpen.value = false
      }
      loadStudentProposals()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al dar de baja el anteproyecto.', 'danger')
    }
  })

  async function downloadProposalPdf(proposal: ProposalItem) {
    if (!proposal) return
    try {
      const res = await downloadProjectPdf(proposal.id)
      const blob = new Blob([res.data], { type: 'application/pdf' })
      const url = window.URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `anteproyecto_${proposal.id}.pdf`
      document.body.appendChild(link)
      link.click()
      document.body.removeChild(link)
      window.URL.revokeObjectURL(url)
    } catch {
      showAlert('Error al descargar el PDF del anteproyecto.', 'danger')
    }
  }

  function handleOpenSearch() {
    openSearch({
      initialSource: 'PROJECTS',
      onSelect: (item: any) => {
        if (item?.id) openDetailModal({ id: item.id })
      },
    })
  }

  function handleAudit(proposal: ProposalItem) {
    showAudit({
      title: `Auditoría — Anteproyecto #${proposal.id}`,
      item: proposal,
    })
  }

  function formatTecNMDate(dateStr?: string | null) {
    if (!dateStr) return '—'
    const d = new Date(dateStr)
    if (Number.isNaN(d.getTime())) return dateStr
    return d.toLocaleDateString('es-MX', {
      day: '2-digit',
      month: 'short',
      year: 'numeric',
    })
  }

  onMounted(() => {
    if (isStaff.value) {
      loadCareersCatalog()
      loadAdvisorsCatalog()
    }
    loadStudentProposals()
  })

  return {
    authStore,
    mutationPending,
    proposals,
    searchTerm,
    statusFilter,
    includeInactive,
    includeCancelled,
    isLoading,
    isSubmitting,
    selectedCareerFilter,
    selectedAdvisorFilter,
    careersList,
    advisorsList,
    pageNumber,
    pageSize,
    totalCount,
    totalPages,
    alertMessage,
    alertType,
    isModalOpen,
    isEditMode,
    formError,
    isDetailOpen,
    selectedProject,
    accreditationDoc,
    cartaAceptacionDoc,
    initialStudent,
    initialCompany,
    initialAdvisor,
    form,
    isStaff,
    canCancelProposal,
    assignedAdvisorName,
    hasAdvisor,
    latestAccreditationProject,
    isAccreditationActive,
    isAccreditationUnderReview,
    isAccreditationReturned,
    isAccreditationCompleted,
    isAccreditationDenied,
    canCreateProposal,
    loadStudentProposals,
    addObjective,
    removeObjective,
    openCreateModal,
    openEditModal,
    openDetailModal,
    downloadDoc,
    downloadAccreditationDoc,
    handleProposalSubmit,
    submitProposal,
    cancelProposal,
    reactivateProposal,
    isChangeStatusModalOpen,
    projectToChangeStatus,
    changeStatusTarget,
    changeStatusComments,
    isChangingStatus,
    openChangeStatusDialog,
    handleConfirmChangeStatus,
    deleteProposal,
    downloadProposalPdf,
    handleOpenSearch,
    handleAudit,
    formatTecNMDate,
  }
}
