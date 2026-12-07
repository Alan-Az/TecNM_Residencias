import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import apiClient from '@/shared/api'

interface AuthUser {
  id?: number
  email?: string | null
  role?: string | null
  permissions?: string[] | null
  fullName?: string | null
  name?: string | null
  controlNumber?: string | null
  isAdmin?: boolean
  is_admin?: boolean
  advisorId?: number | null
  advisor_id?: number | null
  careerId?: number | null
  career_id?: number | null
  careerIds?: number[] | null
  careerName?: string | null
}

interface CentralLoginResponse {
  token: string
  user: AuthUser
}

export const useAuthStore = defineStore('auth', () => {
  const token = ref(sessionStorage.getItem('authToken') || null)
  const user = ref<AuthUser | null>(null)

  // Inicializar usuario desde sessionStorage si existe
  try {
    const cachedUser = sessionStorage.getItem('authUser')
    if (cachedUser) {
      user.value = JSON.parse(cachedUser)
    }
  } catch {
    sessionStorage.removeItem('authUser')
  }

  // --- Getters / Computeds ---
  function hasValidSession() {
    if (!token.value || !user.value) return false
    try {
      const payload = token.value.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')
      const { exp } = JSON.parse(atob(payload))
      return Number.isFinite(exp) && exp * 1000 > Date.now()
    } catch {
      return false
    }
  }

  const isAuthenticated = computed(() => hasValidSession())

  const currentRole = computed(() => {
    return (user.value?.role || '').toLowerCase().replace('_', '')
  })

  const permissions = computed(() => {
    return Array.isArray(user.value?.permissions) ? user.value.permissions : []
  })

  const isAdmin = computed(() => {
    if (!user.value) return false
    return (
      user.value.isAdmin === true ||
      user.value.is_admin === true ||
      currentRole.value === 'admin'
    )
  })

  const isReadOnly = computed(() => {
    return (
      currentRole.value === 'director' ||
      currentRole.value === 'coordinadora' ||
      currentRole.value === 'coordinator'
    )
  })

  const isCoordinator = computed(() => {
    return currentRole.value === 'coordinadora' || currentRole.value === 'coordinator'
  })

  const isCareerHead = computed(() => {
    return currentRole.value === 'jefecarrera' || currentRole.value === 'careerhead'
  })

  const isAdvisor = computed(() => {
    return currentRole.value === 'advisor'
  })

  const isStudent = computed(() => {
    if (!currentRole.value) return false
    return (
      currentRole.value === 'student' ||
      (hasRole('student') &&
        !hasRole(
          'admin',
          'departmenthead',
          'advisor',
          'vinculacion',
          'director',
          'coordinadora',
          'coordinator',
          'jefecarrera',
          'careerhead',
          'academic'
        ))
    )
  })

  const isStaff = computed(() => {
    return !isStudent.value && Boolean(currentRole.value)
  })

  const userAdvisorId = computed(() => {
    return user.value?.advisorId ?? user.value?.advisor_id ?? null
  })

  const userCareerId = computed(() => {
    return user.value?.careerId ?? user.value?.career_id ?? null
  })

  const userCareerIds = computed(() => {
    if (Array.isArray(user.value?.careerIds) && user.value.careerIds.length > 0) {
      return user.value.careerIds
    }
    if (user.value?.careerId) return [user.value.careerId]
    if (user.value?.career_id) return [user.value.career_id]
    return []
  })

  const roleLabel = computed(() => {
    const map: Record<string, string> = {
      admin: 'Administrador',
      departmenthead: 'Jefe de División',
      jefecarrera: 'Jefe de Carrera',
      careerhead: 'Jefe de Carrera',
      coordinadora: 'Coordinadora de Carrera',
      coordinator: 'Coordinadora de Carrera',
      advisor: 'Asesor Académico',
      student: 'Estudiante',
      vinculacion: 'Vinculación',
      director: 'Director (Solo Lectura)',
      academic: 'Académico',
    }
    return map[currentRole.value] || user.value?.role || 'Usuario'
  })

  const userDisplayName = computed(() => {
    if (user.value?.fullName?.trim()) return user.value.fullName.trim()
    if (user.value?.name?.trim()) return user.value.name.trim()
    if (!user.value?.email) return 'Usuario'
    const local = user.value.email.split('@')[0] || ''
    const words = local.split(/[._\-\d]+/).filter(Boolean)
    return words.length
      ? words.map((w) => w.charAt(0).toUpperCase() + w.slice(1)).join(' ')
      : (user.value.controlNumber ? `Estudiante ${user.value.controlNumber}` : local)
  })

  const userAvatarInitials = computed(() => {
    const name = userDisplayName.value
    if (!name || name === '··') return '··'
    const parts = name.split(' ').filter(Boolean)
    if (parts.length >= 2) {
      const p0 = parts[0][0] || ''
      const p1 = parts[1][0] || ''
      return (p0 + p1).toUpperCase()
    }
    return name.slice(0, 2).toUpperCase()
  })

  // --- Helpers de Autorización (RBAC) ---
  function hasRole(...roles: string[]) {
    if (!currentRole.value) return false
    return roles.some(
      (r) => (r || '').toLowerCase().replace('_', '') === currentRole.value
    )
  }

  const DEFAULT_ROLE_PERMISSIONS: Record<string, string[]> = {
    vinculacion: [
      'companies.view', 'companies.create', 'companies.manage', 'companies.import.excel',
      'documents.digital', 'documents.verify', 'documents.letters.generate',
      'students.profile.view', 'students.profile.update', 'students.manage', 'students.eligibility.verify', 'students.import.excel',
      'advisors.view', 'projects.view'
    ],
    departmenthead: [
      'students.manage', 'students.profile.view', 'students.profile.update', 'students.eligibility.verify',
      'advisors.manage',
      'companies.view', 'companies.manage',
      'projects.proposals', 'projects.review', 'projects.delete',
      'activities.schedule',
      'evaluations.advisories', 'evaluations.grading',
      'documents.digital', 'documents.verify',
      'admin.reports'
    ],
    director: [
      'students.profile.view', 'advisors.manage', 'projects.proposals', 'activities.schedule',
      'advisories.session.view', 'evaluations.summary.view', 'documents.digital', 'companies.view',
      'admin.reports', 'reports.export.excel', 'admin.roles'
    ],
    coordinadora: [
      'students.profile.view', 'advisors.manage', 'projects.proposals', 'activities.schedule',
      'advisories.session.view', 'evaluations.summary.view', 'documents.digital', 'companies.view',
      'admin.reports', 'reports.export.excel'
    ],
    coordinator: [
      'students.profile.view', 'advisors.manage', 'projects.proposals', 'activities.schedule',
      'advisories.session.view', 'evaluations.summary.view', 'documents.digital', 'companies.view',
      'admin.reports', 'reports.export.excel'
    ],
    advisor: [
      'projects.review', 'projects.advisor',
      'activities.schedule', 'activities.progress.validate',
      'evaluations.advisories', 'advisories.session.record', 'advisories.session.view',
      'evaluations.grading', 'evaluations.grade.partial', 'evaluations.grade.final', 'evaluations.summary.view',
      'documents.digital', 'documents.verify'
    ],
    student: [
      'students.profile.view', 'students.profile.update',
      'projects.proposals', 'projects.proposal.create', 'projects.proposal.update', 'projects.my',
      'activities.schedule', 'activities.progress.report',
      'evaluations.advisories', 'advisories.session.view', 'advisories.evidence.upload',
      'documents.digital', 'documents.upload', 'documents.my',
      'companies.view'
    ],
    academic: [
      'companies.view', 'companies.manage', 'documents.digital', 'documents.verify', 'projects.proposals', 'projects.review'
    ],
    jefecarrera: [
      'students.profile.view',
      'projects.review',
      'projects.advisor',
      'projects.advisor.assign',
      'activities.schedule',
      'activities.progress.validate',
      'evaluations.advisories', 'advisories.session.record', 'advisories.session.view',
      'evaluations.grading', 'evaluations.grade.partial', 'evaluations.grade.final', 'evaluations.summary.view',
      'documents.digital', 'documents.verify'
    ],
    careerhead: [
      'students.profile.view',
      'projects.review',
      'projects.advisor',
      'projects.advisor.assign',
      'activities.schedule',
      'activities.progress.validate',
      'evaluations.advisories', 'advisories.session.record', 'advisories.session.view',
      'evaluations.grading', 'evaluations.grade.partial', 'evaluations.grade.final', 'evaluations.summary.view',
      'documents.digital', 'documents.verify'
    ]
  }

  function hasPermission(permission: string | null | undefined) {
    if (!permission) return true
    if (isAdmin.value) return true

    // 1. Permisos cargados dinámicamente del backend
    if (Array.isArray(permissions.value) && permissions.value.length > 0) {
      if (
        permissions.value.some(
          (p) =>
            p === permission ||
            permission.startsWith(p + '.') ||
            p.startsWith(permission + '.')
        )
      ) {
        return true
      }
    }

    // 2. Respaldo por matriz oficial de rol si el token en sesión no contiene aún todos los permisos
    const defaultPerms = DEFAULT_ROLE_PERMISSIONS[currentRole.value] || []
    return defaultPerms.some(
      (p) =>
        p === permission ||
        permission.startsWith(p + '.') ||
        p.startsWith(permission + '.')
    )
  }

  const canSeeAudit = computed(() => {
    return !isReadOnly.value && (isAdmin.value || hasRole('admin'))
  })

  const canManageRegistry = computed(() => {
    return (
      !isReadOnly.value &&
      (isAdmin.value ||
        hasPermission('projects.delete') ||
        hasPermission('students.manage') ||
        hasRole('admin', 'departmenthead'))
    )
  })

  const canGrade = computed(() => {
    return (
      !isReadOnly.value &&
      (isAdmin.value ||
        hasPermission('evaluations.grading') ||
        hasRole('admin', 'departmenthead', 'advisor'))
    )
  })

  const canCreateProposal = computed(() => {
    return !isReadOnly.value && (isAdmin.value || currentRole.value === 'student')
  })

  // --- Acciones ---
  async function fetchUserProfile() {
    if (!token.value || !user.value) return
    if (user.value.fullName) return

    try {
      if (currentRole.value === 'student') {
        const response = await apiClient.get<{ firstName?: string; lastName?: string; lastName2?: string; controlNumber?: string; careerId?: number }>('/v1/students/me')
        const data = response.data
        if (data) {
          const full = [data.firstName, data.lastName, data.lastName2]
            .filter(Boolean)
            .join(' ')
            .trim()
          if (full) {
            user.value = {
              ...user.value,
              fullName: full,
              controlNumber: data.controlNumber,
              careerId: data.careerId
            }
            sessionStorage.setItem('authUser', JSON.stringify(user.value))
          }
        }
      } else if (currentRole.value === 'advisor' || currentRole.value === 'jefecarrera' || currentRole.value === 'careerhead') {
        const response = await apiClient.get<{ id?: number; fullName?: string }>('/v1/advisors/me')
        const data = response.data
        if (data?.fullName || data?.id) {
          user.value = {
            ...user.value,
            fullName: data.fullName || user.value.fullName,
            advisorId: data.id || user.value.advisorId
          }
          sessionStorage.setItem('authUser', JSON.stringify(user.value))
        }
      }
    } catch {
      // Si falla, mantiene el fallback
    }
  }

  async function completeCentralLogin() {
    const { data } = await apiClient.post<CentralLoginResponse>('/v1/auth/central/complete')
    token.value = data.token
    user.value = data.user
    sessionStorage.setItem('authToken', data.token)
    sessionStorage.setItem('authUser', JSON.stringify(data.user))
    return data
  }

  function logout() {
    token.value = null
    user.value = null
    sessionStorage.removeItem('authToken')
    sessionStorage.removeItem('authUser')
  }

  // Hidratar nombre de usuario en inicio si falta
  if (token.value && user.value && !user.value.fullName) {
    fetchUserProfile()
  }

  return {
    token,
    user,
    isAuthenticated,
    hasValidSession,
    currentRole,
    permissions,
    isAdmin,
    isReadOnly,
    isCoordinator,
    isCareerHead,
    isAdvisor,
    isStudent,
    isStaff,
    userAdvisorId,
    userCareerId,
    userCareerIds,
    roleLabel,
    userDisplayName,
    userAvatarInitials,
    hasRole,
    hasPermission,
    canSeeAudit,
    canManageRegistry,
    canGrade,
    canCreateProposal,
    fetchUserProfile,
    completeCentralLogin,
    logout,
  }
})
