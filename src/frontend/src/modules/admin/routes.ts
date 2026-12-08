import type { RouteRecordRaw } from 'vue-router'

export const adminRoutes: RouteRecordRaw[] = [
  {
    path: '/admin/reports',
    name: 'AdminReports',
    component: () => import('./views/ReportsView.vue'),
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
    component: () => import('./views/RolesView.vue'),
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
    component: () => import('./views/SystemSettingsView.vue'),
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
    name: 'AdminCareers',
    component: () => import('./views/CareersView.vue'),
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
    component: () => import('./views/CoordinatorDocumentDeadlines.vue'),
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
    component: () => import('./views/StudentFormatReviewView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Revisión de Formatos - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      navActive: 'admin',
    },
  },
]
