import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { UiBasePage, UiBrand, UiShell } from '@/shared/components'

describe('layout options', () => {
  it.each([[true, true], [true, false], [false, true], [false, false]])(
    'renders header %s and sidebar %s independently',
    (showHeader, showSidebar) => {
      const wrapper = mount(UiShell, {
        props: { showHeader, showSidebar },
        slots: { header: '<header />', sidebar: '<aside />', default: '<p>Contenido</p>' },
      })
      expect(wrapper.find('header').exists()).toBe(showHeader)
      expect(wrapper.find('aside').exists()).toBe(showSidebar)
      expect(wrapper.get('.layout').classes().includes('layout--content-only')).toBe(!showSidebar)
      expect(wrapper.get('main').text()).toBe('Contenido')
      wrapper.unmount()
    },
  )

  it.each([[true, true], [true, false], [false, true], [false, false]])(
    'renders title %s and logo %s independently',
    (showTitle, showLogo) => {
      const wrapper = mount(UiBrand, {
        props: { title: 'TecNM', showTitle, showLogo },
        global: { stubs: { RouterLink: { template: '<a><slot /></a>' } } },
      })
      expect(wrapper.text().includes('TecNM')).toBe(showTitle)
      expect(wrapper.find('img').exists()).toBe(showLogo)
      wrapper.unmount()
    },
  )

  it('makes business pages fluid by default and supports a centered layout', async () => {
    const wrapper = mount(UiBasePage)
    expect(wrapper.classes()).toContain('base-page--fluid')
    await wrapper.setProps({ fluid: false })
    expect(wrapper.classes()).not.toContain('base-page--fluid')
    wrapper.unmount()
  })
})
