import type { RouteRecordRaw } from 'vue-router'

export const documentsRoutes: RouteRecordRaw[] = [
  {
    path: '/documents',
    name: 'Documents',
    component: () => import('./views/DocumentsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Expediente Digital - Sistema de Residencias',
      permission: 'documents.digital',
      navActive: 'documents',
    },
  },
]
