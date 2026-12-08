import type { RouteRecordRaw } from 'vue-router'

export const companiesRoutes: RouteRecordRaw[] = [
  {
    path: '/companies',
    name: 'Companies',
    component: () => import('./views/CompaniesView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Empresas Receptoras - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'director', 'coordinadora', 'coordinator', 'jefecarrera', 'careerhead'],
      permission: 'companies.view',
      navActive: 'companies',
    },
  },
]
