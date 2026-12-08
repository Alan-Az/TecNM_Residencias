<script setup lang="ts">
import { useMutation } from '@/shared/composables/useMutation'
import { UiBasePage, UiTable } from '@/shared/components'
import { ref, computed, onMounted } from 'vue'
import { useAuthStore } from '@/modules/auth'
import { useAudit } from '@/shared/composables/useAudit'
import { useConfirm } from '@/shared/composables/useConfirm'
import { resolveGlobalSearchIds } from '@/shared/api/globalSearch'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import TecnmTableToolbar from '@/shared/components/TecnmTableToolbar.vue'
import TecnmExportButton from '@/shared/components/TecnmExportButton.vue'
import {
  deleteRole,
  fetchAllCareers,
  fetchRoleById,
  fetchRoleModulesPermissions,
  fetchRoles,
  fetchRoleUsers,
  saveRole,
  saveRoleUser,
} from '../api/adminApi'

const { guardMutation, mutationPending } = useMutation()

const authStore = useAuthStore()
const { showAudit } = useAudit()
const { confirm } = useConfirm()

const activeTab = ref('roles')
const alertMessage = ref('')
const alertType = ref('info')

// Tab 1: Roles
const roles = ref<Array<Record<string, any>>>([])
const rolesLoading = ref(false)
const rolesError = ref('')
const rolesPageNumber = ref(1)
const rolesPageSize = ref(10)
const rolesTotalCount = ref(0)
const rolesTotalPages = ref(0)
const rolesSearch = ref('')
const rolesSortBy = ref('Name')
const rolesSortDir = ref('asc')
const rolesIncludeInactive = ref(false)

// Tab 2: Usuarios
const users = ref<Array<Record<string, any>>>([])
const usersLoading = ref(false)
const usersError = ref('')
const usersPageNumber = ref(1)
const usersPageSize = ref(10)
const usersTotalCount = ref(0)
const usersTotalPages = ref(0)
const userRoleFilter = ref('all')
const userCareerFilter = ref('all')
const userSearch = ref('')
const usersSortBy = ref('Email')
const usersSortDir = ref('asc')
const usersIncludeInactive = ref(false)

// Catálogos auxiliares
const roleOptions = ref<Array<Record<string, any>>>([])
const allModules = ref<Array<Record<string, any>>>([])

// Modales
const isRoleModalOpen = ref(false)
const isUserModalOpen = ref(false)
const isSubmitting = ref(false)
const userFormError = ref('')

// Formulario de Rol
const roleForm = ref<{
  id: number | null
  code: string
  name: string
  description: string
  permissionIds: number[]
}>({
  id: null,
  code: '',
  name: '',
  description: '',
  permissionIds: [],
})

// Formulario de Usuario
const userForm = ref<{
  userId: number | null
  controlNumber: string
  firstName: string
  lastName: string
  lastName2: string
  email: string
  roleId: string | number
  careerId: number
  careerIds: number[]
  phone: string
  title: string
  curp: string
  gender: string
  academicPeriodId: number
}>({
  userId: null,
  controlNumber: '',
  firstName: '',
  lastName: '',
  lastName2: '',
  email: '',
  roleId: '',
  careerId: 4,
  careerIds: [],
  phone: '',
  title: '',
  curp: '',
  gender: 'Masculino',
  academicPeriodId: 1,
})

const isCoordinatorRole = computed(() => {
  if (!userForm.value.roleId) return false
  const role = roleOptions.value.find((r) => r.id === parseInt(String(userForm.value.roleId), 10))
  if (!role) return false
  const code = (role.code || '').toLowerCase().replace('_', '')
  return code === 'coordinadora' || code === 'coordinator'
})

const ALLOWED_DOMAINS = ['@monclova.tecnm.mx', '@tecnm.mx']
const INSTITUTIONAL_EMAIL_ERROR =
  'Debes ingresar un correo institucional válido (@monclova.tecnm.mx o @tecnm.mx).'

function isInstitutionalEmail(email?: string) {
  const clean = (email || '').replace(/\s+/g, '').toLowerCase()
  return ALLOWED_DOMAINS.some((d) => clean.endsWith(d) && clean.length > d.length)
}

function formatShortRoleLabel(roleCodeOrName?: string) {
  const raw = (roleCodeOrName || '').trim()
  if (!raw) return 'Sin Rol'
  const norm = raw.toLowerCase().replace(/[_\s-]+/g, '')
  const shortMap: Record<string, string> = {
    admin: 'Administrador',
    superadmin: 'Administrador',
    superadministrador: 'Administrador',
    student: 'Estudiante',
    estudiantes: 'Estudiante',
    advisor: 'Asesor',
    asesor: 'Asesor',
    asesoresacademicos: 'Asesor',
    academic: 'Académico',
    academico: 'Académico',
    academicosyjefatura: 'Académico',
    departmenthead: 'Jefe de División',
    jefecarrera: 'Jefe de Carrera',
    careerhead: 'Jefe de Carrera',
    jefedecarrera: 'Jefe de Carrera',
    coordinadora: 'Coordinadora',
    coordinator: 'Coordinadora',
    coordinadoradecarrera: 'Coordinadora',
    vinculacion: 'Vinculación',
    gestiontecnologicayvinculacion: 'Vinculación',
    director: 'Director',
    directordirectivos: 'Director',
  }
  return shortMap[norm] || raw
}

function formatRoleDisplayName(roleCodeOrName?: string) {
  const raw = (roleCodeOrName || '').trim()
  if (!raw) return 'Sin Rol Asignado'
  const norm = raw.toLowerCase().replace(/[_\s-]+/g, '')
  const found = roleOptions.value.find((r) => (r.code || '').toLowerCase().replace(/[_\s-]+/g, '') === norm)
  if (found?.name) return found.name
  const fallbackMap: Record<string, string> = {
    admin: 'Super Administrador',
    superadmin: 'Super Administrador',
    student: 'Estudiantes',
    advisor: 'Asesores Académicos',
    asesor: 'Asesores Académicos',
    academic: 'Académicos y Jefatura',
    academico: 'Académicos y Jefatura',
    departmenthead: 'Académicos y Jefatura',
    jefecarrera: 'Jefe de Carrera',
    careerhead: 'Jefe de Carrera',
    coordinadora: 'Coordinadora de Carrera',
    coordinator: 'Coordinadora de Carrera',
    vinculacion: 'Gestión Tecnológica y Vinculación',
    director: 'Director / Directivos',
  }
  return fallbackMap[norm] || raw
}

function showAlert(message: string, type = 'info') {
  alertMessage.value = message
  alertType.value = type
  setTimeout(() => {
    if (alertMessage.value === message) {
      alertMessage.value = ''
    }
  }, 5000)
}

function switchTab(tab: string) {
  activeTab.value = tab
  if (tab === 'roles') {
    loadRolesData()
  } else {
    loadUsersData()
  }
}

// -------------------------------------------------------------
// Catálogo de Roles
// -------------------------------------------------------------
async function loadRolesData() {
  rolesLoading.value = true
  rolesError.value = ''
  try {
    const matchedIds = await resolveGlobalSearchIds('ROLES', rolesSearch.value, rolesIncludeInactive.value ? 'all' : 'active')
    if (matchedIds && matchedIds.size === 0) {
      roles.value = []
      rolesTotalCount.value = 0
      rolesTotalPages.value = 1
      return
    }
    const params = {
      pageNumber: matchedIds ? 1 : rolesPageNumber.value,
      pageSize: matchedIds ? 200 : rolesPageSize.value,
      sortBy: rolesSortBy.value,
      sortDir: rolesSortDir.value,
      includeInactive: rolesIncludeInactive.value,
    }
    const data = (await fetchRoles(params)) || {}
    let list: Array<Record<string, any>> = data.items || []
    if (matchedIds) {
      list = list.filter((r) => matchedIds.has(Number(r.id)))
      roles.value = list
      rolesTotalCount.value = list.length
      rolesTotalPages.value = 1
    } else {
      roles.value = list
      rolesTotalCount.value = data.totalCount || 0
      rolesTotalPages.value = data.totalPages || 0
    }
  } catch (err: any) {
    rolesError.value = err.response?.data?.message || 'Error al cargar roles del sistema.'
    roles.value = []
  } finally {
    rolesLoading.value = false
  }
}

async function loadRoleOptions() {
  try {
    const data = (await fetchRoles({ pageNumber: 1, pageSize: 50 })) || {}
    roleOptions.value = data.items || []
  } catch {
    roleOptions.value = []
  }
}

async function loadModulesData() {
  try {
    const data = await fetchRoleModulesPermissions()
    allModules.value = Array.isArray(data) ? data : []
  } catch {
    allModules.value = []
  }
}

function toggleRoleSort(field: string) {
  if (rolesSortBy.value.toLowerCase() === field.toLowerCase()) {
    rolesSortDir.value = rolesSortDir.value === 'asc' ? 'desc' : 'asc'
  } else {
    rolesSortBy.value = field
    rolesSortDir.value = 'asc'
  }
  rolesPageNumber.value = 1
  loadRolesData()
}

function changeRolesPage(page: number) {
  rolesPageNumber.value = page
  loadRolesData()
}

function openCreateRoleModal() {
  roleForm.value = {
    id: null,
    code: '',
    name: '',
    description: '',
    permissionIds: [],
  }
  isRoleModalOpen.value = true
}

async function openEditRoleModal(r: Record<string, any>) {
  try {
    const fullRole = (await fetchRoleById(r.id)) || r
    roleForm.value = {
      id: fullRole.id,
      code: fullRole.code,
      name: fullRole.name,
      description: fullRole.description || '',
      permissionIds: (fullRole.permissions || []).map((p: { id: number }) => p.id),
    }
    isRoleModalOpen.value = true
  } catch {
    roleForm.value = {
      id: r.id,
      code: r.code,
      name: r.name,
      description: r.description || '',
      permissionIds: (r.permissions || []).map((p: { id: number }) => p.id),
    }
    isRoleModalOpen.value = true
  }
}

function closeRoleModal() {
  isRoleModalOpen.value = false
}

const handleSaveRole = guardMutation(async () => {
  if (!roleForm.value.name.trim()) {
    showAlert('El nombre del rol es obligatorio.', 'warning')
    return
  }
  if (!roleForm.value.id && !roleForm.value.code.trim()) {
    showAlert('El código del rol es obligatorio.', 'warning')
    return
  }

  isSubmitting.value = true
  const isEdit = !!roleForm.value.id
  const payload = isEdit
    ? {
        name: roleForm.value.name.trim(),
        description: roleForm.value.description.trim(),
        permissionIds: roleForm.value.permissionIds,
      }
    : {
        code: roleForm.value.code.trim().toLowerCase(),
        name: roleForm.value.name.trim(),
        description: roleForm.value.description.trim(),
        permissionIds: roleForm.value.permissionIds,
      }

  try {
    await saveRole(roleForm.value.id, payload)
    showAlert(
      isEdit ? 'Rol actualizado correctamente.' : 'Rol registrado correctamente.',
      'success'
    )
    closeRoleModal()
    await loadRolesData()
    await loadRoleOptions()
  } catch (err: any) {
    const msg = err.response?.data?.message || 'Error al guardar el rol.'
    showAlert(msg, 'danger')
  } finally {
    isSubmitting.value = false
  }
})

const handleDeleteRole = guardMutation(async (r: Record<string, any>) => {
  const ok = await confirm({
    title: 'Eliminar Rol',
    message: `¿Está seguro de que desea eliminar el rol "${r.name}" (${r.code})? Esta acción no se puede deshacer.`,
    okText: 'Eliminar',
    cancelText: 'Cancelar',
  })
  if (!ok) return

  try {
    await deleteRole(r.id)
    showAlert('Rol eliminado correctamente.', 'success')
    await loadRolesData()
    await loadRoleOptions()
  } catch (err: any) {
    const msg = err.response?.data?.message || 'Error al eliminar el rol.'
    showAlert(msg, 'danger')
  }
})

function handleOpenRoleAudit(r: Record<string, any>) {
  showAudit({
    title: `Auditoría — Rol "${r.name}"`,
    item: r,
  })
}

// -------------------------------------------------------------
// Asignación de Roles a Usuarios
// -------------------------------------------------------------
async function loadUsersData() {
  usersLoading.value = true
  usersError.value = ''
  try {
    const matchedIds = await resolveGlobalSearchIds('USERS', userSearch.value, usersIncludeInactive.value ? 'all' : 'active')
    if (matchedIds && matchedIds.size === 0) {
      users.value = []
      usersTotalCount.value = 0
      usersTotalPages.value = 1
      return
    }
    const params = {
      pageNumber: matchedIds ? 1 : usersPageNumber.value,
      pageSize: matchedIds ? 200 : usersPageSize.value,
      roleFilter: userRoleFilter.value,
      sortBy: usersSortBy.value,
      sortDir: usersSortDir.value,
      includeInactive: usersIncludeInactive.value,
      careerId: userCareerFilter.value !== 'all' ? Number(userCareerFilter.value) : undefined,
    }
    const data = (await fetchRoleUsers(params)) || {}
    let list: Array<Record<string, any>> = data.items || []
    if (matchedIds) {
      list = list.filter((u) => matchedIds.has(Number(u.userId ?? u.id)))
      users.value = list
      usersTotalCount.value = list.length
      usersTotalPages.value = 1
    } else {
      users.value = list
      usersTotalCount.value = data.totalCount || 0
      usersTotalPages.value = data.totalPages || 0
    }
  } catch (err: any) {
    usersError.value = err.response?.data?.message || 'Error al cargar usuarios del sistema.'
    users.value = []
  } finally {
    usersLoading.value = false
  }
}

function toggleUserSort(field: string) {
  if (usersSortBy.value.toLowerCase() === field.toLowerCase()) {
    usersSortDir.value = usersSortDir.value === 'asc' ? 'desc' : 'asc'
  } else {
    usersSortBy.value = field
    usersSortDir.value = 'asc'
  }
  usersPageNumber.value = 1
  loadUsersData()
}

function changeUsersPage(page: number) {
  usersPageNumber.value = page
  loadUsersData()
}

function openCreateUserModal() {
  userFormError.value = ''
  userForm.value = {
    userId: null,
    controlNumber: '',
    firstName: '',
    lastName: '',
    lastName2: '',
    email: '',
    roleId: '',
    careerId: 4,
    careerIds: [],
    phone: '',
    title: '',
    curp: '',
    gender: 'Masculino',
    academicPeriodId: 1,
  }
  isUserModalOpen.value = true
}

function openEditUserModal(u: Record<string, any>) {
  userFormError.value = ''
  let firstName = u.firstName || ''
  let lastName = u.lastName || ''
  let lastName2 = u.lastName2 || ''

  if (!firstName && u.fullName) {
    const parts = u.fullName.trim().split(/\s+/)
    firstName = parts[0] || ''
    if (parts.length > 1) {
      lastName = parts.slice(1).join(' ')
    }
  }

  const currentRoleId =
    u.assignedRoles && u.assignedRoles.length > 0
      ? u.assignedRoles[0].id
      : roleOptions.value.find((r) => r.code === u.role)?.id || ''

  let initialCareerIds: number[] = []
  if (Array.isArray(u.careerIds) && u.careerIds.length > 0) {
    initialCareerIds = u.careerIds.map(Number)
  } else if (u.careerId) {
    initialCareerIds = [Number(u.careerId)]
  } else if (u.departmentId) {
    initialCareerIds = [Number(u.departmentId)]
  }

  userForm.value = {
    userId: u.userId,
    controlNumber: u.controlNumber || '',
    firstName,
    lastName,
    lastName2,
    email: u.email,
    roleId: currentRoleId,
    careerId: u.careerId || u.departmentId || 4,
    careerIds: initialCareerIds,
    phone: u.phone || '',
    title: u.title || '',
    curp: u.curp || '',
    gender: u.gender || 'Masculino',
    academicPeriodId: u.academicPeriodId || 1,
  }
  isUserModalOpen.value = true
}

function closeUserModal() {
  isUserModalOpen.value = false
  userFormError.value = ''
}

const handleSaveUser = guardMutation(async () => {
  userFormError.value = ''
  const isEdit = !!userForm.value.userId
  const email = userForm.value.email.trim()

  if (!userForm.value.roleId) {
    userFormError.value = 'Por favor seleccione un rol para el usuario.'
    return
  }

  if (isCoordinatorRole.value && (!userForm.value.careerIds || userForm.value.careerIds.length === 0)) {
    userFormError.value = 'Debe seleccionar al menos una carrera para la coordinadora.'
    return
  }

  if (!isInstitutionalEmail(email)) {
    userFormError.value = INSTITUTIONAL_EMAIL_ERROR
    return
  }

  if (
    !isEdit &&
    (!userForm.value.firstName.trim() ||
      !userForm.value.lastName.trim() ||
      !userForm.value.controlNumber.trim())
  ) {
    userFormError.value =
      'Todos los campos con asterisco son obligatorios para registrar un nuevo usuario.'
    return
  }

  isSubmitting.value = true
  const cleanFirstName = userForm.value.firstName.trim().replace(/\s+/g, ' ')
  const cleanLastName = userForm.value.lastName.trim().replace(/\s+/g, ' ')
  const cleanLastName2 = userForm.value.lastName2 ? userForm.value.lastName2.trim().replace(/\s+/g, ' ') : null
  const fullName = `${cleanFirstName} ${cleanLastName}`.trim()
  const controlNumber = userForm.value.controlNumber ? userForm.value.controlNumber.replace(/\s+/g, '').toUpperCase() : null
  const cleanEmail = email.replace(/\s+/g, '').toLowerCase()

  const primaryCareerId = isCoordinatorRole.value
    ? (userForm.value.careerIds[0] ? parseInt(String(userForm.value.careerIds[0]), 10) : 4)
    : parseInt(String(userForm.value.careerId || 4), 10)

  const payload = {
    email: cleanEmail,
    roleId: parseInt(String(userForm.value.roleId), 10),
    firstName: cleanFirstName || null,
    lastName: cleanLastName || null,
    lastName2: cleanLastName2 || null,
    controlNumber,
    careerId: primaryCareerId,
    careerIds: isCoordinatorRole.value ? userForm.value.careerIds.map(Number) : null,
    fullName,
    title: userForm.value.title ? userForm.value.title.trim().replace(/\s+/g, ' ') : null,
    academicPeriodId: userForm.value.academicPeriodId ? parseInt(String(userForm.value.academicPeriodId), 10) : 1,
    departmentId: primaryCareerId,
    advisorType: 1,
  }

  try {
    await saveRoleUser(userForm.value.userId, payload)
    showAlert(
      isEdit ? 'Usuario y rol actualizados correctamente.' : 'Usuario y rol registrados correctamente.',
      'success'
    )
    closeUserModal()
    await loadUsersData()
  } catch (err: any) {
    const errData = err.response?.data
    let errMsg = errData?.message || errData?.detail || errData?.title
    if (!errMsg && errData?.errors) {
      errMsg = Object.values(errData.errors).flat().join('\n')
    }
    userFormError.value = errMsg || 'Error al guardar el usuario.'
  } finally {
    isSubmitting.value = false
  }
})

function handleOpenUserAudit(u: Record<string, any>) {
  showAudit({
    title: `Auditoría — Usuario ${u.email}`,
    item: {
      ...u,
      id: u.userId,
      title: `${u.fullName || u.email} (${u.controlNumber || 'S/N'})`,
    },
  })
}

function getUserDisplayName(u: Record<string, any>) {
  let displayName = `${u.firstName || ''} ${u.lastName || ''}`.trim()
  if (u.lastName2) displayName += ` ${u.lastName2}`
  return displayName || u.fullName || 'Usuario'
}

const defaultCareers = [
  { id: 1, code: 'INF', name: 'Ingeniería Informática' },
  { id: 2, code: 'IND', name: 'Ingeniería Industrial' },
  { id: 3, code: 'MEC', name: 'Ingeniería Mecatrónica' },
  { id: 4, code: 'IER', name: 'Ingeniería en Energías Renovables' },
  { id: 5, code: 'ELE', name: 'Ingeniería Electrónica' },
  { id: 6, code: 'IGE', name: 'Ingeniería en Gestión Empresarial' },
  { id: 7, code: 'IME', name: 'Ingeniería Mecánica' },
]

const careersOptions = ref<Array<{ id: number; code?: string; name: string }>>([])

const availableCareers = computed(() => {
  return careersOptions.value.length > 0 ? careersOptions.value : defaultCareers
})

function getCareerName(id?: number) {
  if (!id) return ''
  const c = availableCareers.value.find(x => Number(x.id) === Number(id))
  return c ? c.name : ''
}

async function loadCareersOptions() {
  try {
    const list = (await fetchAllCareers()) || []
    careersOptions.value = list.length > 0 ? list : defaultCareers
  } catch {
    careersOptions.value = defaultCareers
  }
}

onMounted(async () => {
  await loadCareersOptions()
  await Promise.all([loadRolesData(), loadRoleOptions(), loadModulesData(), loadUsersData()])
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
        <h1 class="tecnm-page-title">Gestión de Roles, Permisos y Usuarios</h1>
        <p class="tecnm-page-subtitle">Administración exclusiva de accesos y seguridad del sistema (SuperAdministrador)</p>
      </div>
    </div>

    <!-- Pestañas Institucionales -->
    <div class="tecnm-tabs">
      <button
        id="tabRolesBtn"
        type="button"
        class="tecnm-btn tab-btn"
        :class="activeTab === 'roles' ? 'tecnm-btn-primary active' : 'tecnm-btn-secondary'"
        @click="switchTab('roles')"
      >
        Catálogo de Roles
      </button>
      <button
        id="tabUsersBtn"
        type="button"
        class="tecnm-btn tab-btn"
        :class="activeTab === 'users' ? 'tecnm-btn-primary active' : 'tecnm-btn-secondary'"
        @click="switchTab('users')"
      >
        Asignar Rol a Usuario
      </button>
    </div>

    <!-- TAB 1: CATÁLOGO DE ROLES -->
    <div v-show="activeTab === 'roles'" id="tabRoles" class="tab-content active">
      <div class="tecnm-card">
        <div class="tecnm-card-header">
          <h3 class="tecnm-card-title">Roles Registrados</h3>
        </div>

        <TecnmTableToolbar
          v-model="rolesSearch"
          search-placeholder="Buscar por nombre o código..."
          search-id="roleSearchInput"
          @search="rolesPageNumber = 1; loadRolesData()"
        >
          <template #actions>
            <label class="tecnm-switch-label">
              <span class="tecnm-switch">
                <input
                  id="rolesInactiveToggle"
                  v-model="rolesIncludeInactive"
                  type="checkbox"
                  @change="rolesPageNumber = 1; loadRolesData()"
                />
                <span class="tecnm-switch-slider"></span>
              </span>
              Mostrar inactivos
            </label>
            <button
              v-if="!authStore.isReadOnly"
              type="button"
              class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
              @click="openCreateRoleModal"
            >
              + Nuevo Rol
            </button>
          </template>
        </TecnmTableToolbar>

        <div class="tecnm-card-body">
          <UiTable label="Registros administrativos" class="tecnm-table-responsive">
            <table id="rolesTable" class="tecnm-table tecnm-table-striped">
              <thead>
                <tr>
                  <th
                    class="tecnm-th-sortable"
                    @click="toggleRoleSort('Name')"
                  >
                    Rol
                    <span class="tecnm-sort-icon" :class="{ active: rolesSortBy === 'Name' }">
                      {{ rolesSortBy === 'Name' ? (rolesSortDir === 'asc' ? '↑' : '↓') : '↕' }}
                    </span>
                  </th>
                  <th
                    class="tecnm-th-sortable"
                    @click="toggleRoleSort('Description')"
                  >
                    Descripción
                    <span class="tecnm-sort-icon" :class="{ active: rolesSortBy === 'Description' }">
                      {{ rolesSortBy === 'Description' ? (rolesSortDir === 'asc' ? '↑' : '↓') : '↕' }}
                    </span>
                  </th>
                  <th>Permisos Asignados</th>
                  <th class="tecnm-th-actions">Acciones</th>
                </tr>
              </thead>
              <tbody id="rolesTableBody">
                <tr v-if="rolesLoading">
                  <td colspan="4" class="tecnm-table-empty">
                    Cargando roles...
                  </td>
                </tr>
                <tr v-else-if="rolesError">
                  <td colspan="4" class="tecnm-table-empty tecnm-text-danger">
                    {{ rolesError }}
                  </td>
                </tr>
                <tr v-else-if="roles.length === 0">
                  <td colspan="4" class="tecnm-table-empty">
                    No hay roles registrados.
                  </td>
                </tr>
                <tr
                  v-for="r in roles"
                  v-else
                  :key="r.id"
                >
                  <td><strong>{{ formatShortRoleLabel(r.code || r.name) }}</strong></td>
                  <td>{{ r.description || '—' }}</td>
                  <td>
                    <div class="tecnm-d-flex tecnm-gap-1" style="flex-wrap: wrap;">
                      <template v-if="r.permissions && r.permissions.length > 0">
                        <span
                          v-for="p in r.permissions"
                          :key="p.id"
                          class="tecnm-badge tecnm-badge-neutral"
                        >
                          {{ p.name || p.slug }}
                        </span>
                      </template>
                      <span v-else class="tecnm-form-hint">Sin permisos</span>
                    </div>
                  </td>
                  <td>
                    <div class="tecnm-row-actions">
                      <button
                        v-if="!authStore.isReadOnly"
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        @click="openEditRoleModal(r)"
                      >
                        Editar
                      </button>
                      <button
                        v-if="authStore.canSeeAudit"
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        @click="handleOpenRoleAudit(r)"
                      >
                        Auditoría
                      </button>
                      <button
                        v-if="!authStore.isReadOnly"
                        type="button"
                        class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                        @click="handleDeleteRole(r)" :disabled="mutationPending"
                      >
                        Eliminar
                      </button>
                    </div>
                  </td>
                </tr>
              </tbody>
            </table>
          </UiTable>

          <TecnmPagination
            v-if="rolesTotalPages > 1"
            :current-page="rolesPageNumber"
            :total-pages="rolesTotalPages"
            :total-count="rolesTotalCount"
            :page-size="rolesPageSize"
            @page-change="changeRolesPage"
          />
        </div>
      </div>
    </div>

    <!-- TAB 2: ASIGNACIÓN DE USUARIOS -->
    <div v-show="activeTab === 'users'" id="tabUsers" class="tab-content active">
      <div class="tecnm-card">
        <div class="tecnm-card-header">
          <h3 class="tecnm-card-title">Asignación de Roles a Usuarios</h3>
        </div>

        <TecnmTableToolbar
          v-model="userSearch"
          search-placeholder="Buscar por nombre o correo..."
          search-id="userSearchInput"
          @search="usersPageNumber = 1; loadUsersData()"
        >
          <template #filters>
            <select
              id="userRoleFilter"
              v-model="userRoleFilter"
              class="tecnm-form-control tecnm-filter-select"
              style="min-width: 170px;"
              @change="usersPageNumber = 1; loadUsersData()"
            >
              <option value="all">Todos los roles</option>
              <option value="with_role">Con Rol Asignado</option>
              <option value="without_role">Sin Rol Asignado</option>
              <option
                v-for="r in roleOptions"
                :key="r.id"
                :value="r.code"
              >
                {{ r.name }}
              </option>
            </select>

            <select
              id="userCareerFilter"
              v-model="userCareerFilter"
              class="tecnm-form-control tecnm-filter-select"
              aria-label="Filtrar por Carrera"
              style="min-width: 220px;"
              @change="usersPageNumber = 1; loadUsersData()"
            >
              <option value="all">Todas las Carreras</option>
              <option
                v-for="c in availableCareers"
                :key="c.id"
                :value="String(c.id)"
              >
                {{ c.name }} ({{ c.code }})
              </option>
            </select>
          </template>

          <template #actions>
            <label class="tecnm-switch-label">
              <span class="tecnm-switch">
                <input
                  id="usersInactiveToggle"
                  v-model="usersIncludeInactive"
                  type="checkbox"
                  @change="usersPageNumber = 1; loadUsersData()"
                />
                <span class="tecnm-switch-slider"></span>
              </span>
              Mostrar inactivos
            </label>
            <button
              v-if="!authStore.isReadOnly"
              type="button"
              class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
              @click="openCreateUserModal"
            >
              + Registrar Usuario / Asignar Rol
            </button>
          </template>
        </TecnmTableToolbar>

        <div class="tecnm-card-body">
          <UiTable label="Registros administrativos" class="tecnm-table-responsive">
            <table id="usersTable" class="tecnm-table tecnm-table-striped">
              <thead>
                <tr>
                  <th
                    class="tecnm-th-sortable"
                    @click="toggleUserSort('Email')"
                  >
                    Usuario / Correo
                    <span class="tecnm-sort-icon" :class="{ active: usersSortBy === 'Email' }">
                      {{ usersSortBy === 'Email' ? (usersSortDir === 'asc' ? '↑' : '↓') : '↕' }}
                    </span>
                  </th>
                  <th
                    class="tecnm-th-sortable"
                    @click="toggleUserSort('ControlNumber')"
                  >
                    Matrícula
                    <span class="tecnm-sort-icon" :class="{ active: usersSortBy === 'ControlNumber' }">
                      {{ usersSortBy === 'ControlNumber' ? (usersSortDir === 'asc' ? '↑' : '↓') : '↕' }}
                    </span>
                  </th>
                  <th
                    class="tecnm-th-sortable"
                    @click="toggleUserSort('Role')"
                  >
                    Rol Asignado
                    <span class="tecnm-sort-icon" :class="{ active: usersSortBy === 'Role' }">
                      {{ usersSortBy === 'Role' ? (usersSortDir === 'asc' ? '↑' : '↓') : '↕' }}
                    </span>
                  </th>
                  <th>Carrera / Área</th>
                  <th class="tecnm-th-actions">Acciones</th>
                </tr>
              </thead>
              <tbody id="usersTableBody">
                <tr v-if="usersLoading">
                  <td colspan="6" class="tecnm-table-empty">
                    Cargando usuarios...
                  </td>
                </tr>
                <tr v-else-if="usersError">
                  <td colspan="6" class="tecnm-table-empty tecnm-text-danger">
                    {{ usersError }}
                  </td>
                </tr>
                <tr v-else-if="users.length === 0">
                  <td colspan="6" class="tecnm-table-empty">
                    No se encontraron usuarios registrados.
                  </td>
                </tr>
                <tr
                  v-for="u in users"
                  v-else
                  :key="u.userId"
                >
                  <td>
                    <div><strong>{{ getUserDisplayName(u) }}</strong></div>
                    <div class="tecnm-form-hint">{{ u.email }}</div>
                  </td>
                  <td>{{ u.controlNumber || '—' }}</td>
                  <td>
                    <span
                      v-if="u.assignedRoles && u.assignedRoles.length > 0"
                      class="tecnm-badge tecnm-badge-approved"
                    >
                      {{ u.assignedRoles[0].name }}
                    </span>
                    <span
                      v-else-if="u.isAdmin"
                      class="tecnm-badge tecnm-badge-approved"
                    >
                      SuperAdministrador
                    </span>
                    <span
                      v-else-if="u.role"
                      class="tecnm-badge tecnm-badge-approved"
                    >
                      {{ formatRoleDisplayName(u.role) }}
                    </span>
                    <span
                      v-else
                      class="tecnm-badge tecnm-badge-pending"
                    >
                      Sin Rol Asignado
                    </span>
                  </td>
                  <td>
                    <span style="font-size: 0.85rem; color: var(--color-gray-700); font-weight: 500;">
                      {{ u.careerName || getCareerName(u.careerId || u.departmentId) || '—' }}
                    </span>
                  </td>
                  <td>
                    <div class="tecnm-row-actions">
                      <button
                        v-if="!authStore.isReadOnly"
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        @click="openEditUserModal(u)"
                      >
                        Editar Usuario
                      </button>
                      <button
                        v-if="authStore.canSeeAudit"
                        type="button"
                        class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                        @click="handleOpenUserAudit(u)"
                      >
                        Auditoría
                      </button>
                    </div>
                  </td>
                </tr>
              </tbody>
            </table>
          </UiTable>

          <TecnmPagination
            v-if="usersTotalPages > 1"
            :current-page="usersPageNumber"
            :total-pages="usersTotalPages"
            :total-count="usersTotalCount"
            :page-size="usersPageSize"
            @page-change="changeUsersPage"
          />
        </div>
      </div>
    </div>

    <!-- MODAL CREAR / EDITAR ROL -->
    <div
      id="roleModal"
      class="modal-backdrop"
      :class="{ active: isRoleModalOpen }"
      aria-modal="true"
      role="dialog"
    >
      <div class="modal-card">
        <div class="tecnm-modal-header">
          <h3 id="roleModalTitle" class="tecnm-modal-title">
            {{ roleForm.id ? 'Editar Rol' : 'Nuevo Rol' }}
          </h3>
          <button
            type="button"
            class="tecnm-modal-close"
            aria-label="Cerrar"
            @click="closeRoleModal"
          >
            &times;
          </button>
        </div>

        <form :aria-busy="mutationPending" id="roleForm" @submit.prevent="handleSaveRole">
          <div class="tecnm-form-grid">
            <div class="tecnm-form-group">
              <label for="roleCode" class="tecnm-label">Código del Rol *</label>
              <input
                id="roleCode"
                v-model="roleForm.code"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. auditor_calidad"
                :disabled="!!roleForm.id"
                required
              />
            </div>

            <div class="tecnm-form-group">
              <label for="roleName" class="tecnm-label">Nombre del Rol *</label>
              <input
                id="roleName"
                v-model="roleForm.name"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. Auditor de Calidad"
                required
              />
            </div>

            <div class="tecnm-form-group tecnm-form-group-full">
              <label for="roleDescription" class="tecnm-label">Descripción</label>
              <input
                id="roleDescription"
                v-model="roleForm.description"
                type="text"
                class="tecnm-form-control"
                placeholder="Descripción de funciones"
              />
            </div>

            <div class="tecnm-form-group tecnm-form-group-full">
              <label class="tecnm-label">Permisos Jerárquicos por Módulo</label>
              <div
                id="permissionsCatalogContainer"
                class="tecnm-permissions-box"
                style="max-height: 250px; overflow-y: auto; border: 1px solid var(--tecnm-gray-200); padding: 1rem; border-radius: var(--tecnm-radius-sm);"
              >
                <div
                  v-for="m in allModules"
                  :key="m.moduleSlug"
                  class="tecnm-perm-section"
                  style="margin-bottom: 1rem;"
                >
                  <h4 class="tecnm-perm-section-title" style="font-size: 0.875rem; font-weight: 700; color: var(--tecnm-primary-dark); margin-bottom: 0.5rem;">
                    Módulo: {{ m.moduleName }}
                  </h4>
                  <div
                    class="tecnm-perm-section-body"
                    style="display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 0.5rem;"
                  >
                    <label
                      v-for="p in m.permissions"
                      :key="p.id"
                      class="tecnm-perm-checkbox"
                      style="display: flex; align-items: center; gap: 0.5rem; font-size: 0.8125rem;"
                    >
                      <input
                        v-model="roleForm.permissionIds"
                        type="checkbox"
                        :value="p.id"
                      />
                      <span>{{ p.name }}</span>
                    </label>
                  </div>
                </div>
              </div>
            </div>
          </div>

          <div class="tecnm-modal-footer">
            <button
              type="button"
              class="tecnm-btn tecnm-btn-secondary"
              @click="closeRoleModal"
            >
              Cancelar
            </button>
            <button
              type="submit"
              class="tecnm-btn tecnm-btn-primary"
              :disabled="mutationPending || (isSubmitting)"
            >
              {{ isSubmitting ? 'Guardando...' : 'Guardar Rol' }}
            </button>
          </div>
        </form>
      </div>
    </div>

    <!-- MODAL CREAR / EDITAR USUARIO -->
    <div
      id="userRoleModal"
      class="modal-backdrop"
      :class="{ active: isUserModalOpen }"
      aria-modal="true"
      role="dialog"
    >
      <div class="modal-card">
        <div class="tecnm-modal-header">
          <h3 id="userModalTitle" class="tecnm-modal-title">
            {{ userForm.userId ? 'Editar Usuario y Asignar Rol' : 'Registrar Usuario y Asignar Rol' }}
          </h3>
          <button
            type="button"
            class="tecnm-modal-close"
            aria-label="Cerrar"
            @click="closeUserModal"
          >
            &times;
          </button>
        </div>

        <form :aria-busy="mutationPending" id="userRoleForm" @submit.prevent="handleSaveUser">
          <div
            v-if="userFormError"
            id="userFormAlert"
            class="tecnm-alert tecnm-alert-danger"
            style="margin-bottom: 1rem;"
          >
            <span>{{ userFormError }}</span>
          </div>

          <div class="tecnm-form-grid">
            <div class="tecnm-form-group">
              <label for="userControlNumberInput" class="tecnm-label">Número de Control / Matrícula *</label>
              <input
                id="userControlNumberInput"
                v-model="userForm.controlNumber"
                type="text"
                class="tecnm-form-control"
                placeholder="20680123"
                required
              />
            </div>

            <div class="tecnm-form-group">
              <label for="userFirstNameInput" class="tecnm-label">Nombre(s) *</label>
              <input
                id="userFirstNameInput"
                v-model="userForm.firstName"
                type="text"
                class="tecnm-form-control"
                placeholder="Juan"
                required
              />
            </div>

            <div class="tecnm-form-group">
              <label for="userLastNameInput" class="tecnm-label">Apellido Paterno *</label>
              <input
                id="userLastNameInput"
                v-model="userForm.lastName"
                type="text"
                class="tecnm-form-control"
                placeholder="Pérez"
                required
              />
            </div>

            <div class="tecnm-form-group">
              <label for="userLastName2Input" class="tecnm-label">Apellido Materno</label>
              <input
                id="userLastName2Input"
                v-model="userForm.lastName2"
                type="text"
                class="tecnm-form-control"
                placeholder="López"
              />
            </div>

            <div class="tecnm-form-group">
              <label for="userEmailInput" class="tecnm-label">Correo institucional *</label>
              <input
                id="userEmailInput"
                v-model="userForm.email"
                type="email"
                class="tecnm-form-control"
                placeholder="ejemplo@monclova.tecnm.mx"
                required
              />
            </div>

            <div class="tecnm-form-group">
              <label for="userRoleSelect" class="tecnm-label">Rol del Sistema *</label>
              <select
                id="userRoleSelect"
                v-model="userForm.roleId"
                class="tecnm-form-control"
                required
              >
                <option value="">-- Seleccionar Rol --</option>
                <option
                  v-for="r in roleOptions"
                  :key="r.id"
                  :value="r.id"
                >
                  {{ r.name }} ({{ r.code }})
                </option>
              </select>
            </div>

            <div class="tecnm-form-group">
              <label :for="isCoordinatorRole ? undefined : 'userCareerSelect'" class="tecnm-label">
                {{ isCoordinatorRole ? 'Carreras Asignadas (Seleccionar 1 o más) *' : 'Carrera / Área Académica *' }}
              </label>

              <!-- Checkboxes para rol Coordinadora -->
              <div v-if="isCoordinatorRole" class="coordinator-careers-container" id="coordinatorCareersCheckboxes">
                <div
                  v-for="c in availableCareers"
                  :key="c.id"
                  class="coordinator-career-checkbox-item"
                >
                  <label :for="'career-check-' + c.id" class="coordinator-checkbox-label">
                    <input
                      :id="'career-check-' + c.id"
                      type="checkbox"
                      :value="c.id"
                      v-model="userForm.careerIds"
                      class="coordinator-checkbox-input"
                    />
                    <span class="coordinator-career-badge">{{ c.code }}</span>
                    <span class="coordinator-career-text">{{ c.name }}</span>
                  </label>
                </div>
              </div>

              <!-- Combobox para los demás roles -->
              <select
                v-else
                id="userCareerSelect"
                v-model.number="userForm.careerId"
                class="tecnm-form-control"
                required
              >
                <option value="" disabled>-- Seleccionar Carrera --</option>
                <option
                  v-for="c in availableCareers"
                  :key="c.id"
                  :value="c.id"
                >
                  {{ c.name }} ({{ c.code }})
                </option>
              </select>
            </div>

            <div class="tecnm-form-group">
              <label for="userAcademicPeriodSelect" class="tecnm-label">Periodo Académico</label>
              <select
                id="userAcademicPeriodSelect"
                v-model.number="userForm.academicPeriodId"
                class="tecnm-form-control"
              >
                <option :value="1">Ene-Jun 2026</option>
                <option :value="2">Ago-Dic 2026</option>
                <option :value="3">Ene-Jun 2027</option>
                <option :value="4">Ago-Dic 2027</option>
              </select>
            </div>
          </div>

          <div class="tecnm-modal-footer">
            <button
              type="button"
              class="tecnm-btn tecnm-btn-secondary"
              @click="closeUserModal"
            >
              Cancelar
            </button>
            <button
              type="submit"
              class="tecnm-btn tecnm-btn-primary"
              :disabled="mutationPending || (isSubmitting)"
            >
              {{ isSubmitting ? 'Guardando...' : 'Guardar Usuario y Rol' }}
            </button>
          </div>
        </form>
      </div>
    </div>
  </UiBasePage>
</template>

<style scoped>
.coordinator-careers-container {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  max-height: 220px;
  overflow-y: auto;
  padding: 0.75rem;
  background-color: var(--color-bg-light);
  border: 1px solid var(--color-border-medium);
  border-radius: 0.5rem;
}

.coordinator-career-checkbox-item {
  display: flex;
  align-items: center;
}

.coordinator-checkbox-label {
  display: inline-flex;
  align-items: center;
  gap: 0.6rem;
  cursor: pointer;
  width: 100%;
  padding: 0.35rem 0.5rem;
  border-radius: 0.375rem;
  transition: background-color 0.15s ease;
  font-size: 0.875rem;
  color: var(--color-text-primary);
}

.coordinator-checkbox-label:hover {
  background-color: var(--color-border);
}

.coordinator-checkbox-input {
  width: 1.1rem;
  height: 1.1rem;
  accent-color: var(--color-primary);
  cursor: pointer;
}

.coordinator-career-badge {
  display: inline-block;
  font-weight: 700;
  font-size: 0.75rem;
  padding: 0.15rem 0.45rem;
  background-color: var(--color-primary);
  color: var(--color-white);
  border-radius: 0.25rem;
}

.coordinator-career-text {
  flex: 1;
}
</style>
