import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory } from 'vue-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { buildSidebarNavigation } from '@/app/layouts/mainLayout.config'
import { createAppRouter } from '@/app/router'
import { useAuthStore } from '@/modules/auth'
import BackupsView from '@/modules/backups/views/BackupsView.vue'

const {
  mockFetchBackups,
  mockFetchBackupSummary,
  mockCreateBackup,
  mockSyncDiskBackups,
  mockVerifyBackup,
  mockDownloadBackupChain,
  mockDeleteBackup,
  mockConfirm,
} = vi.hoisted(() => ({
  mockFetchBackups: vi.fn(),
  mockFetchBackupSummary: vi.fn(),
  mockCreateBackup: vi.fn(),
  mockSyncDiskBackups: vi.fn(),
  mockVerifyBackup: vi.fn(),
  mockDownloadBackupChain: vi.fn(),
  mockDeleteBackup: vi.fn(),
  mockConfirm: vi.fn(),
}))

vi.mock('@/modules/backups/api/backupsApi', () => ({
  fetchBackups: mockFetchBackups,
  fetchBackupSummary: mockFetchBackupSummary,
  createBackup: mockCreateBackup,
  syncDiskBackups: mockSyncDiskBackups,
  verifyBackup: mockVerifyBackup,
  downloadBackup: vi.fn(),
  downloadBackupChain: mockDownloadBackupChain,
  deleteBackup: mockDeleteBackup,
}))

vi.mock('@/shared/composables/useConfirm', () => ({
  useConfirm: () => ({
    confirm: mockConfirm,
  }),
}))

function authenticate(role) {
  const auth = useAuthStore()
  const encoded = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 }))
  auth.token = `header.${encoded}.signature`
  auth.user = { role, fullName: role }
}

describe('Módulo de Respaldos y Auditoría', () => {
  beforeEach(() => {
    sessionStorage.clear()
    setActivePinia(createPinia())
    vi.clearAllMocks()

    mockFetchBackupSummary.mockResolvedValue({
      lastBackupAt: '2026-08-10T14:30:00Z',
      lastBackupStatus: 'completed',
      lastBackupType: 'full_db',
      lastDurationMs: 1250,
      hoursSinceLastBackup: 2.5,
      rpoCompliant: true,
      rpoTargetHours: 24,
      rtoLastObservedMs: 1250,
      totalDiskUsageBytes: 2048,
      totalBackupsCount: 1,
      completedBackupsCount: 1,
      failedBackupsCount: 0,
      isBackupRunning: false,
    })

    mockFetchBackups.mockResolvedValue({
      items: [
        {
          id: 1,
          snapshotType: 'full_db',
          triggerSource: 'manual',
          status: 'completed',
          fileName: 'backup-20260810.sql.gz',
          relativePath: 'backup-20260810.sql.gz',
          sizeBytes: 2048,
          sha256Checksum: 'abcdef1234567890abcdef1234567890',
          durationMs: 1250,
          startedAt: '2026-08-10T14:30:00Z',
          completedAt: '2026-08-10T14:30:01Z',
          verifiedAt: '2026-08-10T14:31:00Z',
          verificationStatus: 'verified',
          notes: 'Respaldo de prueba',
          isActive: true,
        },
      ],
      totalCount: 1,
      pageNumber: 1,
      pageSize: 10,
      totalPages: 1,
      hasPreviousPage: false,
      hasNextPage: false,
    })
  })

  it('restringe la ruta /admin/backups y el enlace del menú lateral únicamente a admin', async () => {
    const router = createAppRouter(createMemoryHistory())
    authenticate('student')
    await router.push('/admin/backups')
    expect(router.currentRoute.value.fullPath).toBe('/dashboard')

    authenticate('admin')
    await router.push('/admin/backups')
    expect(router.currentRoute.value.name).toBe('AdminBackups')
    expect(router.currentRoute.value.meta.navActive).toBe('backups')

    const nonAdminNav = buildSidebarNavigation({
      isAdmin: false,
      isCoordinator: true,
      isCareerHead: false,
      hasRole: () => false,
      hasPermission: () => true,
    })
    const adminNav = buildSidebarNavigation({
      isAdmin: true,
      isCoordinator: false,
      isCareerHead: false,
      hasRole: (r) => r === 'admin',
      hasPermission: () => true,
    })

    const hasBackupsLink = (nav) =>
      nav.some((group) => group.children?.some((child) => child.to === '/admin/backups'))

    expect(hasBackupsLink(nonAdminNav)).toBe(false)
    expect(hasBackupsLink(adminNav)).toBe(true)
  })

  it('renderiza KPIs, fechas DD/NombreMes/YYYY, bloquea doble envío y usa ConfirmModal al dar de baja', async () => {
    mockConfirm.mockResolvedValue(true)
    mockDeleteBackup.mockResolvedValue({ message: 'Respaldo dado de baja' })

    let resolveCreate
    mockCreateBackup.mockImplementation(
      () =>
        new Promise((resolve) => {
          resolveCreate = resolve
        })
    )

    const wrapper = mount(BackupsView, {
      global: {
        stubs: {
          UiBasePage: { template: '<div><slot /></div>' },
          UiTable: { template: '<div><slot /></div>' },
        },
      },
    })

    await flushPromises()

    expect(wrapper.text()).toContain('Cumple (≤ 24h)')
    expect(wrapper.text()).toContain('10/Agosto/2026')
    expect(wrapper.text()).toContain('backup-20260810.sql.gz')
    expect(wrapper.text()).toContain('Respaldo completo del sistema')
    expect(wrapper.text()).toContain('Respaldo incremental')

    const submitBtn = wrapper.get('#createBackupBtn')
    await wrapper.get('form').trigger('submit')
    expect(submitBtn.attributes('disabled')).toBeDefined()
    expect(wrapper.find('#backupGenerationProgress').exists()).toBe(true)
    expect(wrapper.find('#backupGenerationProgress').attributes('value')).toBeUndefined()
    await wrapper.get('form').trigger('submit')
    expect(mockCreateBackup).toHaveBeenCalledTimes(1)
    expect(mockCreateBackup).toHaveBeenCalledWith({ snapshotType: 'full_system', notes: undefined })

    resolveCreate({ id: 2 })
    await flushPromises()

    const deleteBtn = wrapper.findAll('button').find((b) => b.text().includes('Dar de baja'))
    expect(deleteBtn).toBeDefined()
    await deleteBtn.trigger('click')
    await flushPromises()

    expect(mockConfirm).toHaveBeenCalledTimes(1)
    expect(mockDeleteBackup).toHaveBeenCalledWith(1)
    wrapper.unmount()
  })
})
