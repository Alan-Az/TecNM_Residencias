import { mount } from '@vue/test-utils'
import { expect, it } from 'vitest'
import TecnmAutocomplete from '@/components/common/TecnmAutocomplete.vue'

it('keeps the current advisor selected while assignment is pending', async () => {
  const wrapper = mount(TecnmAutocomplete, {
    props: {
      disabled: true,
      initialItem: { id: 7, fullName: 'Asesora asignada' },
      modelValue: 7,
      globalSearchSource: 'ADVISORS',
    },
  })

  expect(wrapper.get('input').element.disabled).toBe(true)
  expect(wrapper.get('.tecnm-autocomplete-picker-btn').element.disabled).toBe(true)
  const clear = wrapper.get('.tecnm-autocomplete-clear-btn')
  expect(clear.element.disabled).toBe(true)
  await clear.trigger('click')
  expect(wrapper.emitted('clear')).toBeUndefined()
  expect(wrapper.get('.tecnm-autocomplete-selected-title').text()).toBe('Asesora asignada')

  await wrapper.setProps({ disabled: false })
  await clear.trigger('click')
  expect(wrapper.emitted('clear')).toHaveLength(1)
  wrapper.unmount()
})
