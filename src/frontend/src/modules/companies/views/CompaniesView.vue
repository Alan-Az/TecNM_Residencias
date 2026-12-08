<script setup lang="ts">
import { UiBasePage, UiTable } from '@/shared/components'
import TecnmBadge from '@/shared/components/TecnmBadge.vue'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'
import TecnmTableToolbar from '@/shared/components/TecnmTableToolbar.vue'
import TecnmExportButton from '@/shared/components/TecnmExportButton.vue'
import AgreementsTabPanel from '../components/AgreementsTabPanel.vue'
import CompanyFormModal from '../components/CompanyFormModal.vue'
import AgreementFormModal from '../components/AgreementFormModal.vue'
import CompanyImportModal from '../components/CompanyImportModal.vue'
import { useCompaniesDirectory } from '../composables/useCompaniesDirectory'

const {
  authStore,
  mutationPending,
  activeTab,
  canViewAgreements,
  tableColspan,
  switchTab,
  companies,
  isLoading,
  pageNumber,
  pageSize,
  totalCount,
  totalPages,
  searchTerm,
  includeInactive,
  toggleSort,
  getSortIcon,
  isSortActive,
  isExportingPdf,
  alertMessage,
  alertType,
  isModalOpen,
  isEditMode,
  isSubmitting,
  formError,
  form,
  canCreate,
  canImport,
  isImportModalOpen,
  importFile,
  isImporting,
  importError,
  importResult,
  openImportModal,
  handleFileChange,
  handleImportSubmit,
  handleExportPdf,
  handleOpenSearch,
  handleReload,
  handleSearchSubmit,
  clearSearch,
  handlePageChange,
  handleIncludeInactiveChange,
  openCreateModal,
  openEditModal,
  handleSubmit,
  handleDeactivate,
  handleReactivate,
  handleAudit,
  handleDownloadCompanyTemplate,
  agreements,
  isAgreementsLoading,
  agreementPageNumber,
  agreementPageSize,
  agreementTotalCount,
  agreementTotalPages,
  agreementSearchTerm,
  agreementStatusFilter,
  companyPickerSearch,
  filteredCompanyOptions,
  isAgreementModalOpen,
  isAgreementEditMode,
  isAgreementSubmitting,
  agreementFormError,
  agreementForm,
  formatDateDDMMYYYY,
  agreementSortBy,
  agreementSortDir,
  handleAgreementSort,
  loadAgreements,
  handleAgreementSearchSubmit,
  clearAgreementSearch,
  handleAgreementPageChange,
  onAgreementStatusFilterChange,
  openCreateAgreementModal,
  openEditAgreementModal,
  openAgreementModalForCompany,
  toggleCompanyInAgreement,
  removeCompanyFromAgreement,
  getCompanyDetailsById,
  isCompanySelectedInAgreement,
  viewCompanyAgreements,
  handleAgreementSubmit,
  handleDeleteAgreement,
  getAgreementBadgeClass,
} = useCompaniesDirectory()
</script>

<template>
  <UiBasePage>
    <div
      v-if="alertMessage"
      id="alertContainer"
      class="tecnm-alert"
      :class="`tecnm-alert-${alertType}`"
      role="alert"
    >
      <span>{{ alertMessage }}</span>
    </div>

    <div class="tecnm-actions-bar">
      <div>
        <h1 class="tecnm-page-title">
          {{ activeTab === 'companies' ? 'Directorio de Empresas Receptoras' : 'Convenios Institucionales con Empresas' }}
        </h1>
        <p class="tecnm-page-subtitle">
          {{ activeTab === 'companies' ? 'Gestión, consulta y catálogo de organizaciones vinculadas a residencias profesionales' : 'Módulo exclusivo de vinculación para control y seguimiento de convenios formales' }}
        </p>
      </div>
      <div class="tecnm-page-actions">
        <button
          type="button"
          class="tecnm-btn tecnm-btn-secondary"
          @click="handleOpenSearch"
        >
          <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
            <path stroke-linecap="round" stroke-linejoin="round" d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z" />
          </svg>
          <span>Abrir búsqueda</span>
        </button>

        <template v-if="activeTab === 'companies'">
          <button
            v-if="canImport"
            id="openImportCompanyModalBtn"
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            @click="openImportModal"
          >
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" style="margin-right: 0.35rem; display: inline-block; vertical-align: middle;">
              <path stroke-linecap="round" stroke-linejoin="round" d="M3 16.5v2.25A2.25 2.25 0 005.25 21h13.5A2.25 2.25 0 0021 18.75V16.5m-13.5-9L12 3m0 0l4.5 4.5M12 3v13.5" />
            </svg>
            <span>Importar Excel</span>
          </button>
          <button
            v-if="canCreate"
            id="openCompanyModalBtn"
            type="button"
            class="tecnm-btn tecnm-btn-primary"
            @click="openCreateModal"
          >
            + Registrar Nueva Empresa
          </button>
        </template>

        <template v-else-if="activeTab === 'agreements' && canViewAgreements">
          <button
            type="button"
            class="tecnm-btn tecnm-btn-primary"
            @click="openCreateAgreementModal"
          >
            + Registrar Nuevo Convenio
          </button>
        </template>
      </div>
    </div>

    <div v-if="canViewAgreements" class="tecnm-tabs" style="margin-bottom: 1.25rem;">
      <button
        id="tabCompaniesBtn"
        type="button"
        class="tecnm-btn tab-btn"
        :class="activeTab === 'companies' ? 'tecnm-btn-primary active' : 'tecnm-btn-secondary'"
        @click="switchTab('companies')"
      >
        Directorio de Empresas
      </button>
      <button
        id="tabAgreementsBtn"
        type="button"
        class="tecnm-btn tab-btn"
        :class="activeTab === 'agreements' ? 'tecnm-btn-primary active' : 'tecnm-btn-secondary'"
        @click="switchTab('agreements')"
      >
        Convenios de Vinculación
      </button>
    </div>

    <div v-show="activeTab === 'companies'" class="tecnm-card">
      <div class="tecnm-card-header">
        <h3 class="tecnm-card-title">Empresas Registradas</h3>
      </div>

      <TecnmTableToolbar
        v-model="searchTerm"
        search-placeholder="Buscar por nombre, razón social, siglas o RFC..."
        search-id="companySearchInput"
        @search="handleSearchSubmit"
        @clear="clearSearch"
      >
        <template #actions>
          <label v-if="!authStore.isCareerHead" class="tecnm-switch-label">
            <span class="tecnm-switch">
              <input
                id="companyIncludeInactiveToggle"
                v-model="includeInactive"
                type="checkbox"
                @change="handleIncludeInactiveChange"
              />
              <span class="tecnm-switch-slider"></span>
            </span>
            Mostrar inactivas
          </label>
          <button
            id="refreshCompaniesBtn"
            type="button"
            class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
            @click="handleReload"
          >
            Recargar Lista
          </button>
          <TecnmExportButton
            id="exportCompaniesBtn"
            formats="pdf"
            :loading="isExportingPdf"
            @export="handleExportPdf"
          />
        </template>
      </TecnmTableToolbar>

      <div class="tecnm-card-body">
        <div
          v-if="searchTerm"
          class="tecnm-alert tecnm-alert-info"
          style="margin-bottom: 1rem; display: flex; align-items: center; justify-content: space-between;"
        >
          <span>Filtro de búsqueda aplicado: <strong>{{ searchTerm }}</strong></span>
          <button
            type="button"
            class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
            @click="clearSearch"
          >
            Mostrar todas
          </button>
        </div>

        <UiTable label="Empresas receptoras" class="tecnm-table-responsive">
          <table class="tecnm-table tecnm-table-striped">
            <thead>
              <tr>
                <th class="tecnm-th-sortable" @click="toggleSort('Name')">
                  Nombre de la Empresa
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('Name') }">{{ getSortIcon('Name') }}</span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('LegalName')">
                  Razón Social
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('LegalName') }">{{ getSortIcon('LegalName') }}</span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('TradeName')">
                  Nombre Comercial (Siglas)
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('TradeName') }">{{ getSortIcon('TradeName') }}</span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('Rfc')">
                  RFC
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('Rfc') }">{{ getSortIcon('Rfc') }}</span>
                </th>
                <th>Sector / Tamaño</th>
                <th>Ubicación</th>
                <th class="tecnm-th-sortable" @click="toggleSort('ContactName')">
                  Contacto Principal
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('ContactName') }">{{ getSortIcon('ContactName') }}</span>
                </th>
                <th class="tecnm-th-sortable" @click="toggleSort('IsActive')">
                  Estado
                  <span class="tecnm-sort-icon" :class="{ active: isSortActive('IsActive') }">{{ getSortIcon('IsActive') }}</span>
                </th>
                <th v-if="canViewAgreements">Convenio</th>
                <th v-if="!authStore.isStudent" class="tecnm-th-actions">Acciones</th>
              </tr>
            </thead>
            <tbody id="companiesTableBody">
              <tr v-if="isLoading">
                <td :colspan="tableColspan" class="tecnm-table-empty">Cargando catálogo de empresas...</td>
              </tr>
              <tr v-else-if="companies.length === 0">
                <td :colspan="tableColspan" class="tecnm-table-empty">
                  <span v-if="searchTerm">No se encontraron empresas con el término "{{ searchTerm }}".</span>
                  <span v-else-if="includeInactive">No hay empresas registradas en el catálogo.</span>
                  <span v-else>No hay empresas receptoras registradas.</span>
                </td>
              </tr>
              <tr v-for="c in companies" v-else :key="c.id">
                <td><strong>{{ c.name }}</strong></td>
                <td>{{ c.legalName || '—' }}</td>
                <td>
                  <span v-if="c.tradeName" class="tecnm-badge tecnm-badge-secondary" style="font-weight: 600;">{{ c.tradeName }}</span>
                  <span v-else>—</span>
                </td>
                <td>{{ (c.rfc || '—').toUpperCase() }}</td>
                <td>
                  <div v-if="c.sector || c.companySize" style="display: flex; gap: 0.35rem; flex-wrap: wrap; align-items: center;">
                    <span v-if="c.sector" class="tecnm-badge tecnm-badge-secondary" style="font-size: 0.72rem;">{{ c.sector }}</span>
                    <span
                      v-if="c.companySize"
                      class="tecnm-badge"
                      style="font-size: 0.72rem; font-weight: 600; background: var(--color-success-bg); color: var(--color-success-text); border: 1px solid var(--color-success-border);"
                    >
                      {{ c.companySize }}
                    </span>
                  </div>
                  <span v-else class="tecnm-text-muted">—</span>
                </td>
                <td>
                  <div v-if="c.city || c.state">{{ [c.city, c.state].filter(Boolean).join(', ') }}</div>
                  <small v-if="c.street || c.number" class="tecnm-text-muted">
                    {{ c.street }} {{ c.number ? '#' + c.number : '' }}
                  </small>
                  <span v-else-if="!c.city && !c.state">{{ c.address || '—' }}</span>
                </td>
                <td>
                  <div>{{ c.contactName || '—' }}</div>
                  <small class="tecnm-text-muted">{{ c.contactEmail }}</small>
                </td>
                <td>
                  <TecnmBadge :status="c.isActive ? 'Activo' : 'Inactivo'" />
                </td>
                <td v-if="canViewAgreements">
                  <span
                    v-if="c.hasAgreement"
                    class="tecnm-badge tecnm-badge-success"
                    style="cursor: pointer;"
                    title="Ver convenios asociados a esta empresa"
                    @click="viewCompanyAgreements(c)"
                  >
                    Con Convenio
                  </span>
                  <button
                    v-else
                    type="button"
                    class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                    style="font-size: 0.75rem; padding: 0.2rem 0.5rem;"
                    @click="openAgreementModalForCompany(c)"
                  >
                    + Asignar a Convenio
                  </button>
                </td>
                <td v-if="!authStore.isStudent">
                  <div class="tecnm-row-actions">
                    <button
                      v-if="!authStore.isReadOnly && canCreate"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="openEditModal(c)"
                    >
                      Editar
                    </button>
                    <button
                      v-if="authStore.canSeeAudit"
                      type="button"
                      class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                      @click="handleAudit(c)"
                    >
                      Auditoría
                    </button>
                    <template v-if="!authStore.isReadOnly && canCreate">
                      <button
                        v-if="c.isActive"
                        type="button"
                        class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                        :disabled="mutationPending"
                        @click="handleDeactivate(c)"
                      >
                        Desactivar
                      </button>
                      <button
                        v-else
                        type="button"
                        class="tecnm-btn tecnm-btn-success tecnm-btn-sm"
                        :disabled="mutationPending"
                        @click="handleReactivate(c)"
                      >
                        Reactivar
                      </button>
                    </template>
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
            @update:current-page="pageNumber = $event"
            @page-change="handlePageChange"
          />
        </div>
      </div>
    </div>

    <AgreementsTabPanel
      v-if="canViewAgreements"
      v-show="activeTab === 'agreements'"
      :agreements="agreements"
      :is-loading="isAgreementsLoading"
      :page-number="agreementPageNumber"
      :page-size="agreementPageSize"
      :total-count="agreementTotalCount"
      :total-pages="agreementTotalPages"
      :search-term="agreementSearchTerm"
      :status-filter="agreementStatusFilter"
      :sort-by="agreementSortBy"
      :sort-dir="agreementSortDir"
      :mutation-pending="mutationPending"
      :format-date-d-d-m-m-y-y-y-y="formatDateDDMMYYYY"
      :get-agreement-badge-class="getAgreementBadgeClass"
      @update:search-term="val => agreementSearchTerm = val"
      @update:status-filter="val => agreementStatusFilter = val"
      @update:page-number="val => agreementPageNumber = val"
      @search="handleAgreementSearchSubmit"
      @clear-search="clearAgreementSearch"
      @status-change="onAgreementStatusFilterChange"
      @create="openCreateAgreementModal"
      @reload="loadAgreements()"
      @sort="handleAgreementSort"
      @page-change="handleAgreementPageChange"
      @edit="openEditAgreementModal"
      @delete="handleDeleteAgreement"
    />

    <CompanyFormModal
      :is-open="isModalOpen"
      :is-edit-mode="isEditMode"
      :form="form"
      :form-error="formError"
      :is-submitting="isSubmitting"
      :mutation-pending="mutationPending"
      @close="isModalOpen = false"
      @submit="handleSubmit"
    />

    <AgreementFormModal
      v-if="canViewAgreements"
      :is-open="isAgreementModalOpen"
      :is-edit-mode="isAgreementEditMode"
      :form="agreementForm"
      :form-error="agreementFormError"
      :is-submitting="isAgreementSubmitting"
      :mutation-pending="mutationPending"
      :company-picker-search="companyPickerSearch"
      :filtered-company-options="filteredCompanyOptions"
      :get-company-details-by-id="getCompanyDetailsById"
      :is-company-selected-in-agreement="isCompanySelectedInAgreement"
      @close="isAgreementModalOpen = false"
      @submit="handleAgreementSubmit"
      @update:company-picker-search="val => companyPickerSearch = val"
      @toggle-company="toggleCompanyInAgreement"
      @remove-company="removeCompanyFromAgreement"
    />

    <CompanyImportModal
      :is-open="isImportModalOpen"
      :import-error="importError"
      :import-result="importResult"
      :import-file="importFile"
      :is-importing="isImporting"
      :mutation-pending="mutationPending"
      @close="isImportModalOpen = false"
      @submit="handleImportSubmit"
      @download-template="handleDownloadCompanyTemplate"
      @file-change="handleFileChange"
    />
  </UiBasePage>
</template>
