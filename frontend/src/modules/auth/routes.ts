import type { RouteRecordRaw } from 'vue-router'

export const authRoutes: RouteRecordRaw[] = [
  {
    path: '/auth/login',
    name: 'Login',
    component: () => import('./views/LoginView.vue'),
    meta: { isPublic: true, guestOnly: true, title: 'Iniciar Sesión - Sistema de Residencias' },
  },
]
