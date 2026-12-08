import { ref } from 'vue'
import apiClient from '@/shared/api'

export interface AuditRow {
  label: string
  value: string | number
}

export interface AuditItem {
  id?: string | number | null
  title?: string | null
  name?: string | null
  isActive?: boolean
  isVisible?: boolean
  displayOrder?: number | null
  createdAt?: string | null
  createdBy?: string | number | null
  updatedAt?: string | null
  updatedBy?: string | number | null
  deletedAt?: string | null
  deletedBy?: string | number | null
}

export interface ShowAuditOptions {
  title?: string
  item?: AuditItem
  rows?: AuditRow[] | null
}

const isVisible = ref(false)
const auditTitle = ref('Auditoría del Registro')
const auditRows = ref<AuditRow[]>([])
const userNamesCache = ref<Record<string, string>>({})

const MONTH_NAMES_ES = [
  'Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio',
  'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre'
]

export function useAudit() {
  function formatAuditDate(iso?: string | null): string {
    if (!iso) return '—'
    const d = new Date(iso)
    if (Number.isNaN(d.getTime())) return '—'
    const day = String(d.getDate()).padStart(2, '0')
    const monthName = MONTH_NAMES_ES[d.getMonth()]
    const year = d.getFullYear()
    return `${day}/${monthName}/${year}`
  }

  async function loadUserNames(ids?: Array<string | number | null | undefined>) {
    const missing = (ids || []).filter(
      (id): id is string | number => Boolean(id) && !(String(id) in userNamesCache.value)
    )
    if (!missing.length) return

    try {
      const res = await apiClient.get<Record<string, string>>(
        `/v1/auth/users/names?ids=${missing.join(',')}`
      )
      if (res.data) {
        Object.entries(res.data).forEach(([id, name]) => {
          userNamesCache.value[id] = name
        })
      }
    } catch {
      // Si falla, el formateador mostrará "Usuario #id"
    }
  }

  function formatAuditUser(id?: string | number | null): string {
    if (!id) return 'Sistema (semilla)'
    const val = userNamesCache.value[String(id)]
    if (!val) return `Usuario #${id}`
    if (val.includes('@')) {
      const local = val.split('@')[0] || ''
      const words = local.split(/[._\-\d]+/).filter(Boolean)
      return words.length
        ? words.map((w) => w.charAt(0).toUpperCase() + w.slice(1)).join(' ')
        : local
    }
    return val
  }

  async function showAudit({ title = 'Auditoría del Registro', item = {}, rows = null }: ShowAuditOptions = {}) {
    auditTitle.value = title

    if (Array.isArray(rows) && rows.length > 0) {
      auditRows.value = rows
      isVisible.value = true
      return
    }

    const userIds = [item.createdBy, item.updatedBy, item.deletedBy].filter(Boolean)
    if (userIds.length) {
      await loadUserNames(userIds)
    }

    const builtRows: AuditRow[] = [
      { label: 'ID', value: item.id != null ? item.id : '—' },
    ]

    if (item.title) {
      builtRows.push({ label: 'Título', value: item.title })
    } else if (item.name) {
      builtRows.push({ label: 'Nombre', value: item.name })
    }

    builtRows.push(
      { label: 'Estado', value: item.isActive !== false ? 'Activo' : 'Inactivo' },
      { label: 'Visible', value: item.isVisible !== false ? 'Sí' : 'No' },
      { label: 'Orden', value: item.displayOrder != null ? item.displayOrder : 0 },
      { label: 'Creado el', value: formatAuditDate(item.createdAt) },
      { label: 'Creado por', value: formatAuditUser(item.createdBy) },
      { label: 'Actualizado el', value: item.updatedBy ? formatAuditDate(item.updatedAt) : '—' },
      { label: 'Actualizado por', value: item.updatedBy ? formatAuditUser(item.updatedBy) : '—' },
      { label: 'Eliminado el', value: item.deletedAt ? formatAuditDate(item.deletedAt) : '—' },
      { label: 'Eliminado por', value: item.deletedBy ? formatAuditUser(item.deletedBy) : '—' }
    )

    auditRows.value = builtRows
    isVisible.value = true
  }

  function close() {
    isVisible.value = false
  }

  return {
    isVisible,
    auditTitle,
    auditRows,
    formatAuditDate,
    formatAuditUser,
    loadUserNames,
    showAudit,
    close,
  }
}
