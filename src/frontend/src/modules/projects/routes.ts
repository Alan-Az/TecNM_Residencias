import type { RouteRecordRaw } from 'vue-router'

export const projectsRoutes: RouteRecordRaw[] = [
  {
    path: '/projects',
    redirect: '/projects/review',
  },
  {
    path: '/projects/proposal',
    name: 'ProjectProposal',
    component: () => import('./views/ProposalView.vue'),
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
    component: () => import('./views/ReviewView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Anteproyectos de Residencia - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'advisor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'projects.review',
      navActive: 'review',
    },
  },
]
