import type { RouteRecordRaw } from 'vue-router'

export const templatesRoutes: RouteRecordRaw[] = [
  {
    path: '/official-templates',
    name: 'OfficialTemplates',
    component: () => import('./views/OfficialTemplatesView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Formatos Oficiales y Plantillas - Sistema de Residencias',
      navActive: 'official-templates',
    },
  },
]
