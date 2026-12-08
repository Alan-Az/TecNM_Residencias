import type { RouteRecordRaw } from 'vue-router'

export const advisorsRoutes: RouteRecordRaw[] = [
  {
    path: '/advisors',
    name: 'Advisors',
    component: () => import('./views/AdvisorsView.vue'),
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
    component: () => import('./views/AdvisorAssignmentView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Asignación de Asesores - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'academic', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'advisors.manage',
      navActive: 'advisor-assignments',
    },
  },
]
