import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import { useAuthStore } from '@/modules/auth'
import { authRoutes } from '@/modules/auth'
import { dashboardRoutes } from '@/modules/dashboard'
import { studentsRoutes } from '@/modules/students'
import { advisorsRoutes } from '@/modules/advisors'
import { companiesRoutes } from '@/modules/companies'
import { projectsRoutes } from '@/modules/projects'
import { activitiesRoutes } from '@/modules/activities'
import { evaluationsRoutes } from '@/modules/evaluations'
import { documentsRoutes } from '@/modules/documents'
import { templatesRoutes } from '@/modules/templates'
import { adminRoutes } from '@/modules/admin'
import { backupsRoutes } from '@/modules/backups'
import { notificationsRoutes } from '@/modules/notifications'

declare module 'vue-router' {
  interface RouteMeta {
    isPublic?: boolean
    guestOnly?: boolean
    requiresAuth?: boolean
    roles?: string[]
    permission?: string
    navActive?: string
    title?: string
    errorType?: 'forbidden' | 'server'
  }
}

export function createAppRouter(history: RouterHistory) {
  const router = createRouter({
    history,
    routes: [
      { path: '/', redirect: '/dashboard' },
      ...authRoutes,
      ...dashboardRoutes,
      ...studentsRoutes,
      ...advisorsRoutes,
      ...companiesRoutes,
      ...projectsRoutes,
      ...activitiesRoutes,
      ...evaluationsRoutes,
      ...documentsRoutes,
      ...templatesRoutes,
      ...adminRoutes,
      ...backupsRoutes,
      ...notificationsRoutes,
      {
        path: '/error/access-denied',
        name: 'AccessDenied',
        component: () => import('@/shared/views/ErrorView.vue'),
        meta: { isPublic: true, errorType: 'forbidden', title: 'Acceso restringido - Sistema de Residencias' },
      },
      {
        path: '/error/server',
        name: 'ServerError',
        component: () => import('@/shared/views/ErrorView.vue'),
        meta: { isPublic: true, errorType: 'server', title: 'Servicio no disponible - Sistema de Residencias' },
      },
      {
        path: '/:pathMatch(.*)*',
        name: 'NotFound',
        component: () => import('@/shared/views/NotFoundView.vue'),
        meta: { isPublic: true, title: 'Página no encontrada - Sistema de Residencias' },
      },
    ],
    scrollBehavior() {
      return { top: 0 }
    },
  })

  router.beforeEach((to) => {
    const authStore = useAuthStore()
    const hasSession = authStore.hasValidSession()

    if (to.meta.guestOnly && hasSession) return { path: '/dashboard' }

    if (!hasSession && (!to.meta.isPublic || (to.meta.guestOnly && to.query.central !== '1'))) {
      // Residencias solo puede completar un acceso iniciado desde LoginControl
      // (con ticket/cookie de un solo uso). No enviar a localhost: ese host sería
      // la máquina del usuario y no el servidor institucional.
      return { path: '/auth/login', query: { central: '1', reason: 'session-expired' } }
    }

    const { roles, permission } = to.meta
    const hasAllowedRole = roles ? authStore.hasRole(...roles) : false
    if (roles && !authStore.isAdmin && !hasAllowedRole) return { path: '/dashboard' }
    if (permission && !authStore.hasPermission(permission) && !hasAllowedRole) return { path: '/dashboard' }
  })

  router.afterEach((to) => {
    document.title = to.meta.title || 'Sistema de Residencias Profesionales - TecNM'
  })

  return router
}

export default createAppRouter(createWebHistory(import.meta.env.BASE_URL))
