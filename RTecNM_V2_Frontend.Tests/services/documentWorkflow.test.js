import { describe, expect, it, vi } from 'vitest'
import { loadProjectDocuments } from '@/services/documentWorkflow'

describe('document workflow', () => {
  it('loads prerequisites from every page, independently of the visible table', async () => {
    const get = vi.fn()
      .mockResolvedValueOnce({ data: { items: [{ documentType: 'formato_29', status: 'approved' }], totalPages: 2 } })
      .mockResolvedValueOnce({ data: { items: [{ documentType: 'carta_aceptacion' }], totalPages: 2 } })

    const documents = await loadProjectDocuments({ get }, 42)

    expect(documents.map(d => d.documentType)).toEqual(['formato_29', 'carta_aceptacion'])
    expect(get).toHaveBeenNthCalledWith(2, '/v1/documents/project/42', { params: { pageNumber: 2, pageSize: 50 } })
  })
})
