<script setup lang="ts">
import { UiTable } from '@/shared/components'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import type { AgreementItem } from '../composables/useCompaniesDirectory'

defineProps<{
  agreements: AgreementItem[]
  isLoading: boolean
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  searchTerm: string
  statusFilter: string
  sortBy: string
  sortDir: string
  mutationPending: boolean
  formatDateDDMMYYYY: (val?: string | null) => string
  getAgreementBadgeClass: (status?: string) => string
}>()

const emit = defineEmits<{
  'update:searchTerm': [value: string]
  'update:statusFilter': [value: string]
  'update:pageNumber': [value: number]
  search: []
  clearSearch: []
  statusChange: []
  create: []
  reload: []
  sort: [col: string]
  pageChange: [page: number]
  edit: [agreement: AgreementItem]
  delete: [agreement: AgreementItem]
}>()
</script>

<template>
  <div class="tecnm-card">
    <div class="tecnm-card-header">
      <h3 class="tecnm-card-title">Convenios de Vinculación Registrados</h3>
    </div>

    <div class="tecnm-card-toolbar">
      <div style="display: flex; align-items: center; gap: 0.5rem; flex: 1; max-width: 420px;">
        <input
          id="agreementSearchInput"
          :value="searchTerm"
          type="text"
          class="tecnm-form-control"
          placeholder="Buscar por archivo, empresa, giro, PIT..."
          @input="emit('update:searchTerm', ($event.target as HTMLInputElement).value)"
          @keyup.enter="emit('search')"
        />
        <button
          type="button"
          class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
          @click="emit('search')"
        >
          Buscar
        </button>
        <button
          v-if="searchTerm"
          type="button"
          class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
          @click="emit('clearSearch')"
        >
          Limpiar
        </button>
      </div>

      <div class="tecnm-toolbar-actions">
        <div style="display: flex; align-items: center; gap: 0.5rem;">
          <label for="agreementStatusFilterSelect" style="font-size: 0.85rem; font-weight: 500;">Estatus:</label>
          <select
            id="agreementStatusFilterSelect"
            :value="statusFilter"
            class="tecnm-form-control"
            style="min-width: 150px; font-size: 0.85rem;"
            @change="emit('update:statusFilter', ($event.target as HTMLSelectElement).value); emit('statusChange')"
          >
            <option value="all">Todos los Convenios</option>
            <option value="VIGENTE">Vigentes (Activos / Indefinidos)</option>
            <option value="EN_RENOVACION">En Proceso de Renovación</option>
            <option value="VENCIDO">Vencidos (Caducados)</option>
            <option value="CANCELADO">Cancelados</option>
          </select>
        </div>
        <button
          type="button"
          class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
          @click="emit('create')"
        >
          + Registrar Convenio
        </button>
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
          @click="emit('reload')"
        >
          Recargar
        </button>
      </div>
    </div>

    <div class="tecnm-card-body">
      <div
        v-if="searchTerm"
        class="tecnm-alert tecnm-alert-info"
        style="margin-bottom: 1rem; display: flex; align-items: center; justify-content: space-between;"
      >
        <span>Filtro de convenios aplicado: <strong>{{ searchTerm }}</strong></span>
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
          @click="emit('clearSearch')"
        >
          Mostrar todos
        </button>
      </div>

      <UiTable label="Convenios institucionales" class="tecnm-table-responsive">
        <table class="tecnm-table tecnm-table-striped">
          <thead>
            <tr>
              <th class="tecnm-th-sortable" @click="emit('sort', 'ArchiveId')">
                ID ARCHIVO
                <span class="tecnm-sort-icon" :class="{ active: sortBy.toLowerCase() === 'archiveid' }">
                  {{ sortBy.toLowerCase() === 'archiveid' ? (sortDir === 'asc' ? '↑' : '↓') : '↕' }}
                </span>
              </th>
              <th>ESTATUS</th>
              <th class="tecnm-th-sortable" @click="emit('sort', 'ExpirationDate')">
                VIGENCIA
                <span class="tecnm-sort-icon" :class="{ active: sortBy.toLowerCase() === 'expirationdate' }">
                  {{ sortBy.toLowerCase() === 'expirationdate' ? (sortDir === 'asc' ? '↑' : '↓') : '↕' }}
                </span>
              </th>
              <th class="tecnm-th-sortable" @click="emit('sort', 'ProcessStatus')">
                PROCESO
                <span class="tecnm-sort-icon" :class="{ active: sortBy.toLowerCase() === 'processstatus' }">
                  {{ sortBy.toLowerCase() === 'processstatus' ? (sortDir === 'asc' ? '↑' : '↓') : '↕' }}
                </span>
              </th>
              <th class="tecnm-th-sortable" @click="emit('sort', 'PitCode')">
                PIT
                <span class="tecnm-sort-icon" :class="{ active: sortBy.toLowerCase() === 'pitcode' }">
                  {{ sortBy.toLowerCase() === 'pitcode' ? (sortDir === 'asc' ? '↑' : '↓') : '↕' }}
                </span>
              </th>
              <th class="tecnm-th-sortable" @click="emit('sort', 'CiaType')">
                CIA
                <span class="tecnm-sort-icon" :class="{ active: sortBy.toLowerCase() === 'ciatype' }">
                  {{ sortBy.toLowerCase() === 'ciatype' ? (sortDir === 'asc' ? '↑' : '↓') : '↕' }}
                </span>
              </th>
              <th>EMPRESAS VINCULADAS (SECTOR / ALCANCE TIPO 1)</th>
              <th class="tecnm-th-actions">Acciones</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="isLoading">
              <td colspan="8" class="tecnm-table-empty">
                Cargando convenios institucionales...
              </td>
            </tr>
            <tr v-else-if="agreements.length === 0">
              <td colspan="8" class="tecnm-table-empty">
                <span v-if="searchTerm">No se encontraron convenios con "{{ searchTerm }}".</span>
                <span v-else>No hay convenios registrados. Puede hacer clic en "+ Registrar Nuevo Convenio" para crear uno y vincular múltiples empresas.</span>
              </td>
            </tr>
            <tr v-for="a in agreements" v-else :key="a.id">
              <td><strong>{{ a.archiveId || '—' }}</strong></td>
              <td>
                <span class="tecnm-badge" :class="getAgreementBadgeClass(a.status)">
                  {{ a.status }}
                </span>
              </td>
              <td>
                <span v-if="!a.expirationDate" class="tecnm-badge" style="font-size: 0.75rem; background: var(--color-info-badge); color: var(--color-info-text); border: 1px solid var(--color-info-border);">
                  Vigencia Indefinida
                </span>
                <span v-else style="font-weight: 600; font-size: 0.85rem; color: var(--color-text-primary);">
                  {{ a.expirationDateFormatted || formatDateDDMMYYYY(a.expirationDate) }}
                </span>
              </td>
              <td>
                <span v-if="a.processStatus === 'EN_RENOVACION'" class="tecnm-badge tecnm-badge-warning" style="font-size: 0.75rem;">
                  En Renovación
                </span>
                <span v-else-if="a.processStatus === 'CANCELADO'" class="tecnm-badge tecnm-badge-danger" style="font-size: 0.75rem;">
                  Cancelado
                </span>
                <span v-else class="tecnm-text-muted" style="font-size: 0.8rem;">—</span>
              </td>
              <td>{{ a.pitCode || '—' }}</td>
              <td>{{ a.ciaType || '—' }}</td>
              <td>
                <div v-if="a.companies && a.companies.length > 0" style="display: flex; flex-direction: column; gap: 0.35rem;">
                  <div
                    v-for="comp in a.companies"
                    :key="comp.companyId"
                    style="display: flex; align-items: center; gap: 0.4rem; flex-wrap: wrap; background: var(--color-bg-light); padding: 0.25rem 0.5rem; border-radius: 4px; border: 1px solid var(--color-border);"
                  >
                    <strong style="color: var(--color-text-primary); font-size: 0.85rem;">{{ comp.tradeName || comp.companyName }}</strong>
                    <span v-if="comp.sector" class="tecnm-badge tecnm-badge-secondary" style="font-size: 0.7rem;">
                      {{ comp.sector }}
                    </span>
                    <span class="tecnm-badge" :class="comp.agreementScope === 'ESPECÍFICOS' ? 'tecnm-badge-warning' : 'tecnm-badge-info'" style="font-size: 0.7rem;">
                      {{ comp.agreementScope || 'GENERAL' }}
                    </span>
                  </div>
                </div>
                <span v-else class="tecnm-text-muted">Sin empresas vinculadas</span>
              </td>
              <td>
                <div class="tecnm-row-actions">
                  <button
                    type="button"
                    class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                    @click="emit('edit', a)"
                  >
                    Editar
                  </button>
                  <button
                    type="button"
                    class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                    :disabled="mutationPending"
                    @click="emit('delete', a)"
                  >
                    Desactivar
                  </button>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
      </UiTable>

      <div style="margin-top: 1rem;">
        <TecnmPagination
          v-if="totalCount > 0"
          :current-page="pageNumber"
          :page-size="pageSize"
          :total-count="totalCount"
          :total-pages="totalPages"
          @update:current-page="val => emit('update:pageNumber', val)"
          @page-change="val => emit('pageChange', val)"
        />
      </div>
    </div>
  </div>
</template>
