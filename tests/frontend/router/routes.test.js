import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory } from 'vue-router'
import { beforeEach, describe, expect, it } from 'vitest'
import { createAppRouter } from '@/app/router'
import { useAuthStore } from '@/modules/auth'

function authenticate(role) {
  const auth = useAuthStore()
  const encoded = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 }))
  auth.token = `header.${encoded}.signature`
  auth.user = { role, fullName: role }
}

describe('module routes', () => {
  let router

  beforeEach(() => {
    sessionStorage.clear()
    setActivePinia(createPinia())
    router = createAppRouter(createMemoryHistory())
  })

  it.each([false, true])('shows the public not-found page with session status %s', async (authenticated) => {
    if (authenticated) authenticate('student')
    await router.push('/ruta-inexistente')
    expect(router.currentRoute.value.name).toBe('NotFound')
    expect(router.currentRoute.value.fullPath).toBe('/ruta-inexistente')
  })

  it('keeps the LoginControl callback available and redirects existing sessions', async () => {
    await router.push('/auth/login?central=1')
    expect(router.currentRoute.value.name).toBe('Login')
    authenticate('student')
    await router.push('/auth/login?central=1&retry=1')
    expect(router.currentRoute.value.fullPath).toBe('/dashboard')
  })

  it('returns unauthenticated users to the central-login completion route', async () => {
    await router.push('/dashboard')

    expect(router.currentRoute.value.fullPath).toBe('/auth/login?central=1&reason=session-expired')
  })

  it('preserves role-denied redirects and the careers route for admin', async () => {
    authenticate('student')
    await router.push('/admin/careers')
    expect(router.currentRoute.value.fullPath).toBe('/dashboard')
    authenticate('admin')
    await router.push('/admin/careers')
    expect(router.currentRoute.value.name).toBe('AdminCareers')
  })

  it('keeps the projects redirect and allowed advisor review', async () => {
    authenticate('advisor')
    await router.push('/projects')
    expect(router.currentRoute.value.fullPath).toBe('/projects/review')
    expect(router.currentRoute.value.name).toBe('ProjectReview')
  })
})
