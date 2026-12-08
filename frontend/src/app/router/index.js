import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '@/stores/auth'

const routes = [
  {
    path: '/',
    redirect: '/dashboard',
  },
  {
    path: '/auth/login',
    name: 'Login',
    component: () => import('@/modules/auth/views/LoginView.vue'),
    meta: { isPublic: true, title: 'Iniciar Sesión - Sistema de Residencias' },
  },
  {
    path: '/auth/remote-login',
    name: 'RemoteLogin',
    meta: { isPublic: true, title: 'Verificando acceso - Sistema de Residencias' },
    beforeEnter: () => {
      window.location.replace(`/api/v1/auth/central/callback${window.location.search || ''}`)
      return false
    },
  },
  {
    path: '/dashboard',
    name: 'Dashboard',
    component: () => import('@/modules/dashboard/views/DashboardView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Panel Principal - Sistema de Residencias',
      navActive: 'dashboard',
    },
  },
  {
    path: '/students',
    name: 'Students',
    component: () => import('@/modules/students/views/StudentsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Estudiantes - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'advisor', 'asesor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'students.profile.view',
      navActive: 'students',
    },
  },
  {
    path: '/students/profile',
    name: 'StudentProfile',
    component: () => import('@/modules/students/views/StudentProfileView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Perfil de Estudiante - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'advisor', 'asesor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator', 'student'],
      navActive: 'students',
    },
  },
  {
    path: '/advisors',
    name: 'Advisors',
    component: () => import('@/modules/advisors/views/AdvisorsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Asesores - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'advisors.manage',
      navActive: 'advisors',
    },
  },
  {
    path: '/advisors/assignments',
    name: 'AdvisorAssignments',
    component: () => import('@/modules/advisors/views/AdvisorAssignmentView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Asignación de Asesores - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'academic', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'advisors.manage',
      navActive: 'advisor-assignments',
    },
  },
  {
    path: '/companies',
    name: 'Companies',
    component: () => import('@/modules/companies/views/CompaniesView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Empresas Receptoras - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'director', 'coordinadora', 'coordinator', 'jefecarrera', 'careerhead'],
      permission: 'companies.view',
      navActive: 'companies',
    },
  },
  {
    path: '/projects',
    redirect: '/projects/review',
  },
  {
    path: '/projects/proposal',
    name: 'ProjectProposal',
    component: () => import('@/modules/projects/views/ProposalView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Solicitud de Anteproyecto - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'advisor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator', 'student'],
      permission: 'projects.proposals',
      navActive: 'proposal',
    },
  },
  {
    path: '/projects/review',
    name: 'ProjectReview',
    component: () => import('@/modules/projects/views/ReviewView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Anteproyectos de Residencia - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'advisor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'projects.review',
      navActive: 'review',
    },
  },
  {
    path: '/activities/schedule',
    name: 'ActivitySchedule',
    component: () => import('@/modules/activities/views/ScheduleView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Cronograma de Actividades - Sistema de Residencias',
      permission: 'activities.schedule',
      navActive: 'schedule',
    },
  },
  {
    path: '/evaluations',
    name: 'AdvisorySessions',
    component: () => import('@/modules/evaluations/views/AdvisorySessionsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Bitácora de Asesorías - Sistema de Residencias',
      permission: 'evaluations.advisories',
      navActive: 'evaluations',
    },
  },
  {
    path: '/evaluations/timeline',
    name: 'TrackingTimeline',
    component: () => import('@/modules/evaluations/views/TrackingTimelineView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Supervisión de Asesorías - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'academic', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'evaluations.advisories',
      navActive: 'timeline',
    },
  },
  {
    path: '/evaluations/grading',
    name: 'Grading',
    component: () => import('@/modules/evaluations/views/GradingView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Evaluaciones - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'academic', 'advisor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'evaluations.summary.view',
      navActive: 'grading',
    },
  },
  {
    path: '/documents',
    name: 'Documents',
    component: () => import('@/modules/documents/views/DocumentsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Expediente Digital - Sistema de Residencias',
      permission: 'documents.digital',
      navActive: 'documents',
    },
  },
  {
    path: '/official-templates',
    name: 'OfficialTemplates',
    component: () => import('@/modules/templates/views/OfficialTemplatesView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Formatos Oficiales y Plantillas - Sistema de Residencias',
      navActive: 'official-templates',
    },
  },
  {
    path: '/admin/reports',
    name: 'AdminReports',
    component: () => import('@/modules/admin/views/ReportsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Reportes y Liberación - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'director', 'coordinadora', 'coordinator'],
      permission: 'admin.reports',
      navActive: 'reports',
    },
  },
  {
    path: '/admin/roles',
    name: 'AdminRoles',
    component: () => import('@/modules/admin/views/RolesView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Usuarios y Roles - Sistema de Residencias',
      permission: 'admin.roles',
      roles: ['admin'],
      navActive: 'roles',
    },
  },
  {
    path: '/admin/settings',
    name: 'AdminSettings',
    component: () => import('@/modules/admin/views/SystemSettingsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Configuración del Sistema - Sistema de Residencias',
      permission: 'admin.settings',
      roles: ['admin'],
      navActive: 'settings',
    },
  },
  {
    path: '/admin/careers',
    name: 'Careers',
    component: () => import('@/modules/admin/views/CareersView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Gestión de Carreras - Sistema de Residencias',
      permission: 'admin.careers',
      roles: ['admin'],
      navActive: 'admin',
    },
  },
  {
    path: '/admin/document-deadlines',
    name: 'CoordinatorDocumentDeadlines',
    component: () => import('@/modules/admin/views/CoordinatorDocumentDeadlines.vue'),
    meta: {
      requiresAuth: true,
      title: 'Fechas Límite de Formatos - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      navActive: 'admin',
    },
  },
  {
    path: '/admin/document-deadlines/:id',
    name: 'StudentFormatReview',
    component: () => import('@/modules/admin/views/StudentFormatReviewView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Revisión de Formatos - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      navActive: 'admin',
    },
  },
  {
    path: '/notifications/broadcast',
    name: 'BroadcastNotifications',
    component: () => import('@/modules/notifications/views/BroadcastNotificationsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Emisión de Notificaciones - Sistema de Residencias',
      roles: ['admin', 'academic', 'departmenthead', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      navActive: 'broadcast-notifications',
    },
  },
  {
    path: '/:pathMatch(.*)*',
    redirect: '/dashboard',
  },
]

const router = createRouter({
  history: createWebHistory(),
  routes,
  scrollBehavior() {
    return { top: 0 }
  },
})

// Navigation Guards: Autenticación y RBAC
router.beforeEach((to, from, next) => {
  const authStore = useAuthStore()

  // Si ya está autenticado e intenta ir al login, redirigir al dashboard
  if (to.meta.isPublic && authStore.hasValidSession()) {
    return next({ path: '/dashboard' })
  }

  // Si la ruta requiere autenticación y el usuario no está logueado
  if (!to.meta.isPublic && !authStore.hasValidSession()) {
    window.location.replace(import.meta.env.VITE_LOGIN_CONTROL_URL || 'https://localhost:5175')
    return next(false)
  }
  if (to.path === '/auth/login' && !authStore.hasValidSession() && to.query.central !== '1') {
    window.location.replace(import.meta.env.VITE_LOGIN_CONTROL_URL || 'https://localhost:5175')
    return next(false)
  }

  // Si la ruta requiere roles específicos
  if (to.meta.roles && Array.isArray(to.meta.roles)) {
    if (!authStore.isAdmin && !authStore.hasRole(...to.meta.roles)) {
      return next({ path: '/dashboard' })
    }
  }

  // Si la ruta requiere permisos específicos
  if (to.meta.permission && !authStore.hasPermission(to.meta.permission)) {
    if (!to.meta.roles || !authStore.hasRole(...to.meta.roles)) {
      return next({ path: '/dashboard' })
    }
  }

  next()
})

// Actualizar el título de la pestaña del navegador
router.afterEach((to) => {
  document.title = to.meta.title || 'Sistema de Residencias Profesionales - TecNM'
})

export default router
