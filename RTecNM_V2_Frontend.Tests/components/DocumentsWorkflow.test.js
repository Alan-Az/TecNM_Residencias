import { flushPromises, shallowMount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import DocumentsView from '@/views/documents/DocumentsView.vue'

const { get, docs } = vi.hoisted(() => ({ get: vi.fn(), docs: [] }))
vi.mock('vue-router', () => ({ useRoute: () => ({ query: {} }) }))
vi.mock('@/stores/auth', () => ({ useAuthStore: () => ({ hasRole: (...roles) => roles.includes('student'), userCareerIds: [] }) }))
vi.mock('@/composables/useGlobalSearch', () => ({ useGlobalSearch: () => ({ open: vi.fn() }) }))
vi.mock('@/composables/useAudit', () => ({ useAudit: () => ({ showAudit: vi.fn() }) }))
vi.mock('@/composables/useConfirm', () => ({ useConfirm: () => ({ confirm: vi.fn() }) }))
vi.mock('@/services/api', () => ({ default: { get }, getUploadErrorMessage: vi.fn() }))

describe('student document upload options', () => {
  it('refreshes approval and hides approved formats while showing later options', async () => {
    docs.splice(0, docs.length, { documentType: 'carta_aceptacion', status: 'approved', isActive: true }, { documentType: 'formato_29', status: 'uploaded', isActive: true })
    get.mockImplementation(async (url) => {
      if (url === '/v1/projects/me/current') return { data: { id: 1, status: 'approved', title: 'Proyecto' } }
      if (url === '/v1/students/me/document-deadlines') return { data: { formato29Status: 'approved', canUploadSecondPhase: true, isDocumentBlocked: false } }
      return { data: { items: [...docs], totalPages: 1, totalCount: docs.length } }
    })
    const wrapper = shallowMount(DocumentsView)
    await flushPromises()
    docs[1] = { ...docs[1], status: 'approved' }
    await wrapper.findAll('button').find(button => button.text().includes('Subir Documento')).trigger('click')
    await flushPromises()
    const options = () => wrapper.findAll('#uploadDocumentType option').map(option => option.element.value)
    expect(options()).not.toContain('formato_29')
    expect(options()).toEqual(expect.arrayContaining(['formato_29v2', 'formato_30', 'avance_1', 'proyecto_final']))
    docs.push({ documentType: 'formato_29v2', status: 'approved', isActive: true }, { documentType: 'formato_30', status: 'approved', isActive: true })
    await wrapper.findAll('button').find(button => button.text().includes('Subir Documento')).trigger('click')
    await flushPromises()
    expect(options()).not.toContain('formato_29v2')
    expect(options()).not.toContain('formato_30')
    wrapper.unmount()
  })
})
