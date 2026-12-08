import type { RouteRecordRaw } from 'vue-router'

export const evaluationsRoutes: RouteRecordRaw[] = [
  {
    path: '/evaluations',
    name: 'AdvisorySessions',
    component: () => import('./views/AdvisorySessionsView.vue'),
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
    component: () => import('./views/TrackingTimelineView.vue'),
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
    component: () => import('./views/GradingView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Evaluaciones - Sistema de Residencias',
      roles: ['admin', 'departmenthead', 'academic', 'advisor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'evaluations.summary.view',
      navActive: 'grading',
    },
  },
]
