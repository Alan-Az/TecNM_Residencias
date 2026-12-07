import type { RouteRecordRaw } from 'vue-router'

export const notificationsRoutes: RouteRecordRaw[] = [
  {
    path: '/notifications/broadcast',
    name: 'BroadcastNotifications',
    component: () => import('./views/BroadcastNotificationsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Emisión de Notificaciones - Sistema de Residencias',
      roles: ['admin', 'academic', 'departmenthead', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      navActive: 'broadcast-notifications',
    },
  },
]
