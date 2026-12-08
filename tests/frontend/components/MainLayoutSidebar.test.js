import { shallowMount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import MainLayout from '@/app/layouts/MainLayout.vue'
import UiShell from '@/shared/components/UiShell.vue'

vi.mock('vue-router', () => ({
  useRoute: () => ({ meta: {}, fullPath: '/dashboard' }),
  useRouter: () => ({ push: vi.fn() }),
}))
vi.mock('@/modules/auth', () => ({
  useAuthStore: () => ({
    isAuthenticated: true,
    isAdmin: false,
    isCoordinator: false,
    isCareerHead: false,
    hasRole: () => false,
    hasPermission: () => false,
    fetchUserProfile: vi.fn(),
  }),
}))

describe('menú lateral', () => {
  it('permite ocultar y mostrar la navegación con el estado accesible sincronizado', async () => {
    const wrapper = shallowMount(MainLayout, {
      global: {
        mocks: { $route: { fullPath: '/dashboard' } },
        stubs: {
          UiShell,
          UiHeader: { template: '<header><slot /></header>' },
          RouterView: true,
        },
      },
    })
    const button = wrapper.get('button[aria-controls="app-sidebar"]')
    const sidebar = wrapper.get('#app-sidebar')
    expect(button.attributes('aria-expanded')).toBe('true')
    expect(sidebar.element.style.display).not.toBe('none')
    await button.trigger('click')
    expect(button.attributes('aria-expanded')).toBe('false')
    expect(sidebar.element.style.display).toBe('none')
    expect(wrapper.get('.layout').classes()).toContain('layout--content-only')
    await button.trigger('click')
    expect(button.attributes('aria-expanded')).toBe('true')
    expect(sidebar.element.style.display).not.toBe('none')
    wrapper.unmount()
  })
})
