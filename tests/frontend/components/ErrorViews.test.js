import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory } from 'vue-router'
import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createAppRouter } from '@/app/router'
import LoginView from '@/modules/auth/views/LoginView.vue'
import NotFoundView from '@/shared/views/NotFoundView.vue'
import ErrorView from '@/shared/views/ErrorView.vue'
import { useAuthStore } from '@/modules/auth'

describe('Error and access restriction views', () => {
  let router

  beforeEach(() => {
    sessionStorage.clear()
    setActivePinia(createPinia())
    router = createAppRouter(createMemoryHistory())
  })

  it('shows pending academic requirements in LoginView without raw error text', async () => {
    const auth = useAuthStore()
    vi.spyOn(auth, 'completeCentralLogin').mockRejectedValue({
      isAxiosError: true,
      response: {
        status: 403,
        data: { message: 'Requisitos pendientes: Servicio Social, Actividades Complementarias' },
      },
    })

    await router.push('/auth/login?central=1')
    const wrapper = mount(LoginView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    expect(wrapper.text()).toContain('Requisitos pendientes')
    expect(wrapper.text()).toContain('No cumples con los requisitos para Residencias')
    expect(wrapper.text()).toContain('Servicio Social')
    expect(wrapper.text()).toContain('Actividades Complementarias')
    expect(wrapper.text()).toContain('Ir al portal institucional')
  })

  it('sanitizes raw 500 server exceptions in LoginView', async () => {
    const auth = useAuthStore()
    vi.spyOn(auth, 'completeCentralLogin').mockRejectedValue({
      isAxiosError: true,
      response: {
        status: 500,
        data: { message: 'System.NullReferenceException at /app/src/AuthService.cs' },
      },
    })

    await router.push('/auth/login?central=1')
    const wrapper = mount(LoginView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    expect(wrapper.text()).toContain('Servicio no disponible')
    expect(wrapper.text()).toContain('No fue posible validar tu acceso')
    expect(wrapper.text()).not.toContain('NullReferenceException')
    expect(wrapper.text()).not.toContain('/app/src')
  })

  it('renders minimalist 404 NotFoundView and 403/500 ErrorView routes', async () => {
    await router.push('/ruta-no-existe')
    const notFound = mount(NotFoundView, { global: { plugins: [router] } })
    expect(notFound.text()).toContain('404')
    expect(notFound.text()).toContain('Página no encontrada')

    await router.push('/error/access-denied')
    const forbidden = mount(ErrorView, { global: { plugins: [router] } })
    expect(forbidden.text()).toContain('403')
    expect(forbidden.text()).toContain('No tienes permisos para ver esta sección')

    await router.push('/error/server')
    const serverErr = mount(ErrorView, { global: { plugins: [router] } })
    expect(serverErr.text()).toContain('500')
    expect(serverErr.text()).toContain('No fue posible procesar la solicitud')
  })
})
