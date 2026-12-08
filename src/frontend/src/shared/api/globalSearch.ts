import apiClient from './index'

interface GlobalSearchInput {
  sourceKey: string
  searchText?: string | null
  searchColumn?: string
  pageNumber?: number
  pageSize?: number
  statusFilter?: string
}

interface SearchResponse {
  rows?: { id?: string | number; Id?: string | number; ID?: string | number }[]
  pagination?: { totalCount?: number }
}

/**
 * Ejecuta una búsqueda de tabla obligatoriamente a través del módulo de Búsquedas Global
 * respaldado por vistas SQL (`POST /api/v1/searches/filter-paged`).
 */
export async function searchViaGlobalModule({
  sourceKey,
  searchText,
  searchColumn = '*',
  pageNumber = 1,
  pageSize = 50,
  statusFilter = 'all',
}: GlobalSearchInput) {
  const res = await apiClient.post<SearchResponse>('/v1/searches/filter-paged', {
    sourceKey,
    searchColumn,
    searchText: String(searchText || '').trim(),
    matchOption: 'Contains',
    statusFilter,
    pageNumber,
    pageSize,
  })
  const rows = res.data?.rows || []
  const matchedIds = new Set(
    rows
      .map((row) => row.id ?? row.Id ?? row.ID)
      .filter((id) => id !== undefined && id !== null)
      .map((id) => Number(id))
  )
  return {
    rows,
    totalCount: res.data?.pagination?.totalCount ?? rows.length,
    matchedIds,
  }
}

/**
 * Devuelve un Set de IDs coincidentes desde el módulo global cuando hay término de búsqueda,
 * o `null` cuando el buscador está vacío.
 */
export async function resolveGlobalSearchIds(sourceKey: string, searchText?: string | null, statusFilter = 'all') {
  const trimmed = String(searchText || '').trim()
  if (!trimmed) return null
  const { matchedIds } = await searchViaGlobalModule({
    sourceKey,
    searchText: trimmed,
    statusFilter,
    pageSize: 50,
  })
  return matchedIds
}
