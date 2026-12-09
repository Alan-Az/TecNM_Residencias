import { describe, expect, it, vi } from 'vitest'

describe('useTheme', () => {
  it('persists the selected mode and follows the system until a mode is selected', async () => {
    const listeners = {}
    const media = {
      matches: false,
      addEventListener: (name, listener) => { listeners[name] = listener },
    }
    vi.stubGlobal('matchMedia', () => media)
    localStorage.removeItem('theme')
    document.documentElement.dataset.theme = 'light'

    const { useTheme } = await import('@/shared/composables/useTheme')
    const { dark } = useTheme()

    media.matches = true
    listeners.change({ matches: true })
    expect(dark.value).toBe(true)
    expect(localStorage.getItem('theme')).toBeNull()

    dark.value = false
    expect(localStorage.getItem('theme')).toBe('light')
    expect(document.documentElement.dataset.theme).toBe('light')

    listeners.change({ matches: true })
    expect(dark.value).toBe(false)
    vi.unstubAllGlobals()
  })
})
