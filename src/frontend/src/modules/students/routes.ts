import type { RouteRecordRaw } from 'vue-router'

export const studentsRoutes: RouteRecordRaw[] = [
  {
    path: '/students',
    name: 'Students',
    component: () => import('./views/StudentsView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Estudiantes - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'advisor', 'asesor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator'],
      permission: 'students.profile.view',
      navActive: 'students',
    },
  },
  {
    path: '/students/profile',
    name: 'StudentProfile',
    component: () => import('./views/StudentProfileView.vue'),
    meta: {
      requiresAuth: true,
      title: 'Perfil de Estudiante - Sistema de Residencias',
      roles: ['admin', 'vinculacion', 'departmenthead', 'academic', 'advisor', 'asesor', 'director', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator', 'student'],
      navActive: 'students',
    },
  },
]
