import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useAuthStore } from '@/modules/auth'
import { useConfirm } from '@/shared/composables/useConfirm'
import { useAudit } from '@/shared/composables/useAudit'
import { useGlobalSearch } from '@/shared/composables/useGlobalSearch'
import { useMutation } from '@/shared/composables/useMutation'
import { useTableSort } from '@/shared/composables/useTableSort'
import { getUploadErrorMessage } from '@/shared/api'
import { resolveGlobalSearchIds } from '@/shared/api/globalSearch'
import {
  activateCompany,
  createCompany,
  createCompanyAgreement,
  deactivateCompany,
  deleteCompanyAgreement,
  downloadCompanyImportTemplate,
  exportCompanies,
  fetchCompanies,
  fetchCompanyAgreements,
  fetchCompanyById,
  fetchCompanyOptions,
  importCompaniesExcel,
  updateCompany,
  updateCompanyAgreement,
} from '../api/companiesApi'

export interface CompanyItem {
  id: number
  name: string
  legalName?: string
  tradeName?: string
  rfc?: string
  sector?: string
  companySize?: string
  street?: string
  number?: string
  colonia?: string
  city?: string
  state?: string
  postalCode?: string
  contactName?: string
  contactEmail?: string
  contactPhone?: string
  isActive?: boolean
  [key: string]: any
}

export interface CompanyFormState {
  name: string
  legalName: string
  tradeName: string
  rfc: string
  sector: string
  companySize: string
  street: string
  number: string
  colonia: string
  city: string
  state: string
  postalCode: string
  contactName: string
  contactEmail: string
  contactPhone: string
}

export interface AgreementCompanyLink {
  companyId: number
  agreementScope: string
}

export interface AgreementFormState {
  archiveId: string
  hasExpirationDate: boolean
  expirationDate: string
  processStatus: string
  pitCode: string
  ciaType: string
  companies: AgreementCompanyLink[]
}

export interface AgreementItem {
  id: number
  archiveId?: string
  expirationDate?: string | null
  expirationDateFormatted?: string
  processStatus?: string
  pitCode?: string
  ciaType?: string
  companies?: Array<{ companyId?: number; id?: number; agreementScope?: string; [key: string]: any }>
  [key: string]: any
}

export function useCompaniesDirectory() {
  const { guardMutation, mutationPending } = useMutation()
  const route = useRoute()
  const authStore = useAuthStore()
  const { confirm } = useConfirm()
  const { showAudit } = useAudit()
  const { open: openSearch } = useGlobalSearch()

  const activeTab = ref<'companies' | 'agreements'>('companies')

  const canViewAgreements = computed(() => {
    return authStore.isAdmin || authStore.hasRole('vinculacion')
  })

  const tableColspan = computed(() => {
    let count = 8
    if (canViewAgreements.value) count++
    if (!authStore.isStudent) count++
    return count
  })

  function switchTab(tab: 'companies' | 'agreements') {
    activeTab.value = tab
    if (tab === 'agreements') {
      loadAgreements()
    } else {
      loadCompanies()
    }
  }

  // Directorio de empresas
  const companies = ref<CompanyItem[]>([])
  const isLoading = ref(false)
  const pageNumber = ref(1)
  const pageSize = ref(10)
  const totalCount = ref(0)
  const totalPages = ref(0)
  const searchTerm = ref('')
  const includeInactive = ref(false)
  const { sortBy, sortDir, toggleSort, getSortIcon, isSortActive } = useTableSort(
    'Name',
    'asc',
    () => {
      pageNumber.value = 1
      loadCompanies({ silent: true })
    }
  )
  const isExportingPdf = ref(false)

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

  // Modal Formulario de Empresa
  const isModalOpen = ref(false)
  const isEditMode = ref(false)
  const editingCompanyId = ref<number | null>(null)
  const isSubmitting = ref(false)
  const formError = ref('')

  const form = ref<CompanyFormState>({
    name: '',
    legalName: '',
    tradeName: '',
    rfc: '',
    sector: '',
    companySize: '',
    street: '',
    number: '',
    colonia: '',
    city: '',
    state: '',
    postalCode: '',
    contactName: '',
    contactEmail: '',
    contactPhone: '',
  })

  const canCreate = computed(() => authStore.isAdmin || authStore.hasRole('admin', 'vinculacion', 'director'))
  const canImport = computed(() => authStore.isAdmin || authStore.hasRole('admin', 'vinculacion', 'director'))

  // Modal Importar Excel
  const isImportModalOpen = ref(false)
  const importFile = ref<File | null>(null)
  const isImporting = ref(false)
  const importError = ref('')
  const importResult = ref<Record<string, any> | null>(null)

  function openImportModal() {
    importFile.value = null
    isImporting.value = false
    importError.value = ''
    importResult.value = null
    isImportModalOpen.value = true
  }

  function handleFileChange(event: Event) {
    const target = event.target as HTMLInputElement | null
    const files = target?.files
    if (files && files.length > 0) {
      const file = files[0]
      if (file.size > 5 * 1024 * 1024) {
        importError.value = 'No se pudo seleccionar: el archivo supera el límite permitido de 5MB.'
        importFile.value = null
        if (target) target.value = ''
        return
      }
      importFile.value = file
      importError.value = ''
    } else {
      importFile.value = null
    }
  }

  const handleImportSubmit = guardMutation(async () => {
    importError.value = ''
    importResult.value = null
    if (!importFile.value) {
      importError.value = 'Seleccione un archivo Excel (.xlsx o .xls).'
      return
    }

    isImporting.value = true
    const formData = new FormData()
    formData.append('file', importFile.value)

    try {
      const data = await importCompaniesExcel(formData)
      importResult.value = data
      showAlert(`Importación finalizada. ${data.successCount} empresas procesadas exitosamente.`, 'success')
      pageNumber.value = 1
      loadCompanies()
      loadCompanyOptions()
    } catch (err) {
      importError.value = getUploadErrorMessage(err as Parameters<typeof getUploadErrorMessage>[0], 'importar las empresas')
    } finally {
      isImporting.value = false
    }
  })

  async function handleExportPdf() {
    isExportingPdf.value = true
    try {
      const params = {
        search: searchTerm.value.trim() || undefined,
        includeInactive: includeInactive.value,
        sortBy: sortBy.value,
        sortDir: sortDir.value,
      }
      const res = await exportCompanies(params)
      const blob = new Blob([res.data], { type: 'application/pdf' })
      const url = window.URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `empresas_receptoras_${new Date().toISOString().slice(0, 10)}.pdf`
      link.click()
      window.URL.revokeObjectURL(url)
      showAlert('Directorio de empresas exportado correctamente.', 'success')
    } catch {
      showAlert('Error al exportar el directorio de empresas.', 'danger')
    } finally {
      isExportingPdf.value = false
    }
  }

  function handleOpenSearch() {
    openSearch({
      initialSource: 'COMPANIES',
      onSelect: (item: any) => {
        if (!item) return
        searchTerm.value = item.name || item.rfc || String(item.id || '')
        pageNumber.value = 1
        loadCompanies()
      },
    })
  }

  function handleReload() {
    searchTerm.value = ''
    pageNumber.value = 1
    loadCompanies()
  }

  function handleSearchSubmit() {
    pageNumber.value = 1
    loadCompanies()
  }

  function clearSearch() {
    searchTerm.value = ''
    pageNumber.value = 1
    loadCompanies()
  }

  function handlePageChange(newPage: number) {
    pageNumber.value = newPage
    loadCompanies()
  }

  function handleIncludeInactiveChange() {
    pageNumber.value = 1
    loadCompanies()
  }

  async function loadCompanies({ silent = false } = {}) {
    if (!silent) isLoading.value = true
    try {
      const matchedIds = await resolveGlobalSearchIds('COMPANIES', searchTerm.value, includeInactive.value ? 'all' : 'active')
      if (matchedIds && matchedIds.size === 0) {
        companies.value = []
        totalCount.value = 0
        totalPages.value = 1
        return
      }
      const params = {
        pageNumber: matchedIds ? 1 : pageNumber.value,
        pageSize: matchedIds ? 200 : pageSize.value,
        includeInactive: includeInactive.value,
        sortBy: sortBy.value,
        sortDir: sortDir.value,
      }
      const data = await fetchCompanies(params)
      let list: CompanyItem[] = Array.isArray(data) ? data : (data.items || [])
      if (matchedIds) {
        list = list.filter((c) => matchedIds.has(Number(c.id)))
        companies.value = list
        totalCount.value = list.length
        totalPages.value = 1
      } else {
        companies.value = list
        totalCount.value = data.totalCount ?? companies.value.length
        totalPages.value = data.totalPages ?? (Math.ceil(totalCount.value / pageSize.value) || 1)
      }
    } catch (err: any) {
      if (!silent) {
        showAlert(err.response?.data?.message || 'Error al cargar directorio de empresas.', 'danger')
        companies.value = []
      }
    } finally {
      if (!silent) isLoading.value = false
    }
  }

  function openCreateModal() {
    isEditMode.value = false
    editingCompanyId.value = null
    form.value = {
      name: '',
      legalName: '',
      tradeName: '',
      rfc: '',
      sector: '',
      companySize: '',
      street: '',
      number: '',
      colonia: '',
      city: '',
      state: '',
      postalCode: '',
      contactName: '',
      contactEmail: '',
      contactPhone: '',
    }
    formError.value = ''
    isModalOpen.value = true
  }

  async function openEditModal(company: CompanyItem) {
    try {
      const c = await fetchCompanyById(company.id)
      isEditMode.value = true
      editingCompanyId.value = c.id
      form.value = {
        name: c.name || '',
        legalName: c.legalName || '',
        tradeName: c.tradeName || '',
        rfc: (c.rfc || '').toUpperCase(),
        sector: c.sector || '',
        companySize: c.companySize || '',
        street: c.street || '',
        number: c.number || '',
        colonia: c.colonia || '',
        city: c.city || '',
        state: c.state || '',
        postalCode: c.postalCode || '',
        contactName: c.contactName || '',
        contactEmail: c.contactEmail || '',
        contactPhone: c.contactPhone || '',
      }
      formError.value = ''
      isModalOpen.value = true
    } catch {
      showAlert('Error al cargar datos de la empresa.', 'danger')
    }
  }

  const handleSubmit = guardMutation(async () => {
    formError.value = ''
    const nameVal = form.value.name.trim() || form.value.legalName.trim() || form.value.tradeName.trim()
    if (!nameVal) {
      formError.value = 'Ingrese el nombre de la empresa.'
      return
    }
    if (!form.value.contactName.trim()) {
      formError.value = 'Ingrese el nombre del contacto principal.'
      return
    }
    if (!form.value.contactEmail.trim()) {
      formError.value = 'Ingrese el correo electrónico de contacto.'
      return
    }
    if (!form.value.companySize) {
      formError.value = 'Seleccione el tamaño de la empresa.'
      return
    }

    isSubmitting.value = true
    const payload = {
      name: nameVal,
      legalName: form.value.legalName.trim() || undefined,
      tradeName: form.value.tradeName.trim() || undefined,
      rfc: form.value.rfc.trim() ? form.value.rfc.trim().toUpperCase() : null,
      sector: form.value.sector.trim() || undefined,
      companySize: form.value.companySize.trim() || undefined,
      street: form.value.street.trim() || undefined,
      number: form.value.number.trim() || undefined,
      colonia: form.value.colonia.trim() || undefined,
      city: form.value.city.trim() || undefined,
      state: form.value.state.trim() || undefined,
      postalCode: form.value.postalCode.trim() || undefined,
      contactName: form.value.contactName.trim(),
      contactEmail: form.value.contactEmail.trim(),
      contactPhone: form.value.contactPhone.trim() || undefined,
    }

    try {
      if (isEditMode.value && editingCompanyId.value != null) {
        await updateCompany(editingCompanyId.value, payload)
        showAlert('Empresa receptora actualizada correctamente.', 'success')
      } else {
        await createCompany(payload)
        showAlert('Empresa receptora registrada exitosamente.', 'success')
      }
      isModalOpen.value = false
      loadCompanies()
      loadCompanyOptions()
    } catch (err: any) {
      formError.value =
        err.response?.data?.message ||
        'Error al guardar la empresa. Verifique los datos ingresados.'
    } finally {
      isSubmitting.value = false
    }
  })

  const handleDeactivate = guardMutation(async (company: CompanyItem) => {
    const confirmed = await confirm({
      title: 'Desactivar Empresa',
      message: `¿Está seguro de desactivar a la empresa "${company.name}"?`,
      okText: 'Desactivar',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    try {
      await deactivateCompany(company.id)
      showAlert('Empresa desactivada correctamente.', 'success')
      loadCompanies()
      loadCompanyOptions()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al desactivar empresa.', 'danger')
    }
  })

  const handleReactivate = guardMutation(async (company: CompanyItem) => {
    try {
      await activateCompany(company.id)
      showAlert('Empresa reactivada correctamente.', 'success')
      loadCompanies()
      loadCompanyOptions()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al reactivar empresa.', 'danger')
    }
  })

  function handleAudit(company: CompanyItem) {
    showAudit({
      title: `Auditoría — Empresa ${company.name}`,
      item: company,
    })
  }

  async function handleDownloadCompanyTemplate() {
    try {
      const res = await downloadCompanyImportTemplate()
      const blob = new Blob([res.data], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' })
      const url = window.URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = 'Plantilla_Empresas.xlsx'
      document.body.appendChild(link)
      link.click()
      document.body.removeChild(link)
      window.URL.revokeObjectURL(url)
    } catch {
      showAlert('Error al descargar la plantilla de empresas.', 'danger')
    }
  }

  // Convenios Institucionales (N:M)
  const agreements = ref<AgreementItem[]>([])
  const isAgreementsLoading = ref(false)
  const agreementPageNumber = ref(1)
  const agreementPageSize = ref(10)
  const agreementTotalCount = ref(0)
  const agreementTotalPages = ref(0)
  const agreementSearchTerm = ref('')
  const agreementStatusFilter = ref('all')

  const allCompanyOptions = ref<CompanyItem[]>([])
  const companyPickerSearch = ref('')

  async function loadCompanyOptions() {
    try {
      allCompanyOptions.value = (await fetchCompanyOptions()) || []
    } catch {
      allCompanyOptions.value = []
    }
  }

  const filteredCompanyOptions = computed(() => {
    const term = companyPickerSearch.value.trim().toLowerCase()
    if (!term) return allCompanyOptions.value
    return allCompanyOptions.value.filter((c) =>
      (c.name || '').toLowerCase().includes(term) || (c.rfc || '').toLowerCase().includes(term)
    )
  })

  const isAgreementModalOpen = ref(false)
  const isAgreementEditMode = ref(false)
  const editingAgreementId = ref<number | null>(null)
  const isAgreementSubmitting = ref(false)
  const agreementFormError = ref('')

  const agreementForm = ref<AgreementFormState>({
    archiveId: '',
    hasExpirationDate: false,
    expirationDate: '',
    processStatus: '',
    pitCode: '5.1.2',
    ciaType: 'USO COMPARTIDO',
    companies: [],
  })

  function formatDateDDMMYYYY(dateVal?: string | null) {
    if (!dateVal) return '—'
    const s = String(dateVal).trim()
    if (/^\d{1,2}\/\d{1,2}\/\d{4}$/.test(s)) return s
    try {
      const d = new Date(s)
      if (Number.isNaN(d.getTime())) return s
      const day = String(d.getUTCDate()).padStart(2, '0')
      const month = String(d.getUTCMonth() + 1).padStart(2, '0')
      const year = d.getUTCFullYear()
      return `${day}/${month}/${year}`
    } catch {
      return s
    }
  }

  const agreementSortBy = ref('ArchiveId')
  const agreementSortDir = ref('asc')

  function handleAgreementSort(col: string) {
    if (agreementSortBy.value.toLowerCase() === col.toLowerCase()) {
      agreementSortDir.value = agreementSortDir.value === 'asc' ? 'desc' : 'asc'
    } else {
      agreementSortBy.value = col
      agreementSortDir.value = 'asc'
    }
    agreementPageNumber.value = 1
    loadAgreements()
  }

  async function loadAgreements({ silent = false } = {}) {
    if (!canViewAgreements.value) return
    if (!silent) isAgreementsLoading.value = true
    try {
      const params = {
        pageNumber: agreementPageNumber.value,
        pageSize: agreementPageSize.value,
        search: agreementSearchTerm.value.trim() || undefined,
        status: agreementStatusFilter.value !== 'all' ? agreementStatusFilter.value : undefined,
        sortBy: agreementSortBy.value,
        sortDir: agreementSortDir.value,
      }
      const data = await fetchCompanyAgreements(params)
      agreements.value = Array.isArray(data) ? data : (data.items || [])
      agreementTotalCount.value = data.totalCount ?? agreements.value.length
      agreementTotalPages.value = data.totalPages ?? (Math.ceil(agreementTotalCount.value / agreementPageSize.value) || 1)
    } catch (err: any) {
      if (!silent) {
        showAlert(err.response?.data?.message || 'Error al cargar convenios institucionales.', 'danger')
        agreements.value = []
      }
    } finally {
      if (!silent) isAgreementsLoading.value = false
    }
  }

  function handleAgreementSearchSubmit() {
    agreementPageNumber.value = 1
    loadAgreements()
  }

  function clearAgreementSearch() {
    agreementSearchTerm.value = ''
    agreementPageNumber.value = 1
    loadAgreements()
  }

  function handleAgreementPageChange(newPage: number) {
    agreementPageNumber.value = newPage
    loadAgreements()
  }

  function onAgreementStatusFilterChange() {
    agreementPageNumber.value = 1
    loadAgreements()
  }

  function openCreateAgreementModal() {
    isAgreementEditMode.value = false
    editingAgreementId.value = null
    companyPickerSearch.value = ''
    agreementFormError.value = ''
    agreementForm.value = {
      archiveId: '',
      hasExpirationDate: false,
      expirationDate: '',
      processStatus: '',
      pitCode: '5.1.2',
      ciaType: 'USO COMPARTIDO',
      companies: [],
    }
    loadCompanyOptions()
    isAgreementModalOpen.value = true
  }

  function openEditAgreementModal(agreement: AgreementItem) {
    isAgreementEditMode.value = true
    editingAgreementId.value = agreement.id
    companyPickerSearch.value = ''
    agreementFormError.value = ''
    const hasExp = Boolean(agreement.expirationDate)
    agreementForm.value = {
      archiveId: agreement.archiveId || '',
      hasExpirationDate: hasExp,
      expirationDate: agreement.expirationDateFormatted || (hasExp ? formatDateDDMMYYYY(agreement.expirationDate) : ''),
      processStatus: agreement.processStatus || '',
      pitCode: agreement.pitCode || '5.1.2',
      ciaType: agreement.ciaType || 'USO COMPARTIDO',
      companies: (agreement.companies || []).map((c) => ({
        companyId: c.companyId || c.id || 0,
        agreementScope: c.agreementScope || 'GENERAL',
      })),
    }
    loadCompanyOptions()
    isAgreementModalOpen.value = true
  }

  function openAgreementModalForCompany(company: CompanyItem) {
    isAgreementEditMode.value = false
    editingAgreementId.value = null
    companyPickerSearch.value = ''
    agreementFormError.value = ''
    agreementForm.value = {
      archiveId: '',
      hasExpirationDate: false,
      expirationDate: '',
      processStatus: '',
      pitCode: '5.1.2',
      ciaType: 'USO COMPARTIDO',
      companies: [{ companyId: company.id, agreementScope: 'GENERAL' }],
    }
    loadCompanyOptions()
    isAgreementModalOpen.value = true
  }

  function toggleCompanyInAgreement(companyId: number) {
    const index = agreementForm.value.companies.findIndex((c) => c.companyId === companyId)
    if (index >= 0) {
      agreementForm.value.companies.splice(index, 1)
    } else {
      agreementForm.value.companies.push({ companyId, agreementScope: 'GENERAL' })
    }
  }

  function removeCompanyFromAgreement(companyId: number) {
    agreementForm.value.companies = agreementForm.value.companies.filter((c) => c.companyId !== companyId)
  }

  function getCompanyDetailsById(id: number) {
    const found = allCompanyOptions.value.find((c) => c.id === id)
    return found || { id, name: `Empresa #${id}`, sector: '—', tradeName: undefined, rfc: '' }
  }

  function isCompanySelectedInAgreement(companyId: number) {
    return agreementForm.value.companies.some((c) => c.companyId === companyId)
  }

  function viewCompanyAgreements(company: CompanyItem) {
    activeTab.value = 'agreements'
    agreementSearchTerm.value = company.name || company.rfc || ''
    agreementPageNumber.value = 1
    loadAgreements()
  }

  const handleAgreementSubmit = guardMutation(async () => {
    agreementFormError.value = ''
    if (!agreementForm.value.companies || agreementForm.value.companies.length === 0) {
      agreementFormError.value = 'Debe seleccionar al menos una empresa para vincular al convenio.'
      return
    }

    let expirationDatePayload: string | null = null
    if (agreementForm.value.hasExpirationDate) {
      const raw = (agreementForm.value.expirationDate || '').trim()
      if (!raw) {
        agreementFormError.value = 'Debe ingresar la fecha de caducidad en formato día/mes/año (ej. 25/12/2026) o desactivar la fecha de caducidad.'
        return
      }
      const match = raw.match(/^(\d{1,2})\/(\d{1,2})\/(\d{4})$/)
      if (!match) {
        agreementFormError.value = 'El formato de fecha de caducidad debe ser día/mes/año (ej. 25/12/2026).'
        return
      }
      const day = parseInt(match[1], 10)
      const month = parseInt(match[2], 10)
      const year = parseInt(match[3], 10)
      if (month < 1 || month > 12 || day < 1 || day > 31 || year < 1900 || year > 2100) {
        agreementFormError.value = 'La fecha de caducidad ingresada no es válida.'
        return
      }
      expirationDatePayload = `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`
    }

    isAgreementSubmitting.value = true
    const payload = {
      archiveId: agreementForm.value.archiveId.trim() || undefined,
      expirationDate: expirationDatePayload,
      processStatus: isAgreementEditMode.value ? (agreementForm.value.processStatus || null) : null,
      pitCode: agreementForm.value.pitCode.trim() || undefined,
      ciaType: agreementForm.value.ciaType.trim() || undefined,
      companies: agreementForm.value.companies.map((c) => ({
        companyId: c.companyId,
        agreementScope: c.agreementScope || 'GENERAL',
      })),
    }

    try {
      if (isAgreementEditMode.value && editingAgreementId.value != null) {
        await updateCompanyAgreement(editingAgreementId.value, payload)
        showAlert('Convenio institucional actualizado exitosamente.', 'success')
      } else {
        await createCompanyAgreement(payload)
        showAlert('Convenio institucional registrado exitosamente.', 'success')
      }
      isAgreementModalOpen.value = false
      loadAgreements()
      loadCompanies()
    } catch (err: any) {
      agreementFormError.value =
        err.response?.data?.message || 'Error al guardar los datos del convenio.'
    } finally {
      isAgreementSubmitting.value = false
    }
  })

  const handleDeleteAgreement = guardMutation(async (agreement: AgreementItem) => {
    const confirmed = await confirm({
      title: 'Desactivar Convenio',
      message: `¿Está seguro de desactivar el convenio "${agreement.archiveId || 'Convenio #' + agreement.id}"?`,
      okText: 'Desactivar',
      cancelText: 'Cancelar',
    })
    if (!confirmed) return

    try {
      await deleteCompanyAgreement(agreement.id)
      showAlert('Convenio desactivado correctamente.', 'success')
      loadAgreements()
      loadCompanies()
    } catch (err: any) {
      showAlert(err.response?.data?.message || 'Error al desactivar convenio.', 'danger')
    }
  })

  function getAgreementBadgeClass(status?: string) {
    const s = String(status || '').toUpperCase()
    if (s.includes('VIGENTE')) return 'tecnm-badge-success'
    if (s.includes('VENCIDO')) return 'tecnm-badge-danger'
    if (s.includes('RENOV') || s.includes('STAND')) return 'tecnm-badge-warning'
    if (s.includes('CANCEL')) return 'tecnm-badge-secondary'
    return 'tecnm-badge-secondary'
  }

  watch(
    () => route.query.id,
    async (newId) => {
      if (newId) {
        try {
          const data = await fetchCompanyById(String(newId))
          if (data) {
            searchTerm.value = data.name || data.rfc || ''
            pageNumber.value = 1
            loadCompanies()
          }
        } catch {}
      }
    }
  )

  onMounted(() => {
    loadCompanyOptions()
    if (route.query.tab === 'agreements' && canViewAgreements.value) {
      activeTab.value = 'agreements'
      loadAgreements()
    } else {
      if (route.query.search) {
        searchTerm.value = String(route.query.search)
      }
      if (route.query.id) {
        fetchCompanyById(String(route.query.id)).then((data) => {
          if (data) {
            searchTerm.value = data.name || data.rfc || ''
          }
          loadCompanies()
        }).catch(() => loadCompanies())
      } else {
        loadCompanies()
      }
    }
  })

  return {
    authStore,
    mutationPending,
    activeTab,
    canViewAgreements,
    tableColspan,
    switchTab,
    companies,
    isLoading,
    pageNumber,
    pageSize,
    totalCount,
    totalPages,
    searchTerm,
    includeInactive,
    sortBy,
    sortDir,
    toggleSort,
    getSortIcon,
    isSortActive,
    isExportingPdf,
    alertMessage,
    alertType,
    isModalOpen,
    isEditMode,
    isSubmitting,
    formError,
    form,
    canCreate,
    canImport,
    isImportModalOpen,
    importFile,
    isImporting,
    importError,
    importResult,
    openImportModal,
    handleFileChange,
    handleImportSubmit,
    handleExportPdf,
    handleOpenSearch,
    handleReload,
    handleSearchSubmit,
    clearSearch,
    handlePageChange,
    handleIncludeInactiveChange,
    loadCompanies,
    openCreateModal,
    openEditModal,
    handleSubmit,
    handleDeactivate,
    handleReactivate,
    handleAudit,
    handleDownloadCompanyTemplate,
    agreements,
    isAgreementsLoading,
    agreementPageNumber,
    agreementPageSize,
    agreementTotalCount,
    agreementTotalPages,
    agreementSearchTerm,
    agreementStatusFilter,
    companyPickerSearch,
    filteredCompanyOptions,
    isAgreementModalOpen,
    isAgreementEditMode,
    isAgreementSubmitting,
    agreementFormError,
    agreementForm,
    formatDateDDMMYYYY,
    agreementSortBy,
    agreementSortDir,
    handleAgreementSort,
    loadAgreements,
    handleAgreementSearchSubmit,
    clearAgreementSearch,
    handleAgreementPageChange,
    onAgreementStatusFilterChange,
    openCreateAgreementModal,
    openEditAgreementModal,
    openAgreementModalForCompany,
    toggleCompanyInAgreement,
    removeCompanyFromAgreement,
    getCompanyDetailsById,
    isCompanySelectedInAgreement,
    viewCompanyAgreements,
    handleAgreementSubmit,
    handleDeleteAgreement,
    getAgreementBadgeClass,
  }
}
