import type { RouteRecordRaw } from 'vue-router'

export const activitiesRoutes: RouteRecordRaw[] = [
  {
    path: '/activities/schedule',
    name: 'ActivitySchedule',
    component: () => import('./views/ScheduleView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Cronograma de Actividades - Sistema de Residencias',
      permission: 'activities.schedule',
      navActive: 'schedule',
    },
  },
]
