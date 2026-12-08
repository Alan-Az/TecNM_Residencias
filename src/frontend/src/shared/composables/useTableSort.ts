import { ref } from 'vue'

export type SortDirection = 'asc' | 'desc'

/**
 * Composable estandarizado para manejo reactivo de ordenamiento en tablas TecNM.
 * Soporta tanto ordenamiento del lado del servidor (server-side via onSortChange)
 * como ordenamiento del lado del cliente (client-side con computeds).
 */
export function useTableSort(
  defaultSortBy = 'Id',
  defaultSortDir: SortDirection = 'asc',
  onSortChange: ((sortBy: string, sortDir: SortDirection) => void) | null = null
) {
  const sortBy = ref(defaultSortBy)
  const sortDir = ref<SortDirection>(defaultSortDir)

  function toggleSort(column: string) {
    if (!column) return

    if (sortBy.value.toLowerCase() === column.toLowerCase()) {
      sortDir.value = sortDir.value === 'asc' ? 'desc' : 'asc'
    } else {
      sortBy.value = column
      sortDir.value = 'asc'
    }

    if (typeof onSortChange === 'function') {
      onSortChange(sortBy.value, sortDir.value)
    }
  }

  function getSortIcon(column: string) {
    if (!column || sortBy.value.toLowerCase() !== column.toLowerCase()) return '↕'
    return sortDir.value === 'asc' ? '↑' : '↓'
  }

  function isSortActive(column: string) {
    if (!column) return false
    return sortBy.value.toLowerCase() === column.toLowerCase()
  }

  function setSort(column: string, direction: SortDirection = 'asc') {
    sortBy.value = column
    sortDir.value = direction
    if (typeof onSortChange === 'function') {
      onSortChange(sortBy.value, sortDir.value)
    }
  }

  return {
    sortBy,
    sortDir,
    toggleSort,
    getSortIcon,
    isSortActive,
    setSort,
  }
}
