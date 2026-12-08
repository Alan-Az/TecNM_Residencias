<script setup lang="ts">
import type { AgreementFormState, CompanyItem } from '../composables/useCompaniesDirectory'

defineProps<{
  isOpen: boolean
  isEditMode: boolean
  form: AgreementFormState
  formError: string
  isSubmitting: boolean
  mutationPending: boolean
  companyPickerSearch: string
  filteredCompanyOptions: CompanyItem[]
  getCompanyDetailsById: (id: number) => Partial<CompanyItem>
  isCompanySelectedInAgreement: (id: number) => boolean
}>()

const emit = defineEmits<{
  close: []
  submit: []
  'update:companyPickerSearch': [value: string]
  toggleCompany: [id: number]
  removeCompany: [id: number]
}>()
</script>

<template>
  <div
    v-if="isOpen"
    id="agreementModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal-card" style="max-width: 760px;">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">
          {{ isEditMode ? 'Editar Convenio Institucional' : 'Registrar Nuevo Convenio Institucional' }}
        </h3>
        <button
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <form :aria-busy="mutationPending" @submit.prevent="emit('submit')">
        <div
          v-if="formError"
          class="tecnm-alert tecnm-alert-danger"
          style="margin-bottom: 1rem;"
          role="alert"
        >
          <span>{{ formError }}</span>
        </div>

        <div :style="isEditMode ? 'display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem;' : 'display: block; margin-bottom: 1rem;'">
          <div class="tecnm-form-group">
            <label for="agreementArchiveIdInput" class="tecnm-label">ID ARCHIVO</label>
            <input
              id="agreementArchiveIdInput"
              v-model="form.archiveId"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. CV-2025-01 / Carpeta 4"
              maxlength="50"
              :disabled="isSubmitting"
            />
          </div>

          <div v-if="isEditMode" class="tecnm-form-group">
            <label for="agreementProcessStatusSelect" class="tecnm-label">PROCESO DEL CONVENIO</label>
            <select
              id="agreementProcessStatusSelect"
              v-model="form.processStatus"
              class="tecnm-form-control"
              :disabled="isSubmitting"
            >
              <option value="">Ninguno (Vigencia Normal)</option>
              <option value="EN_RENOVACION">En Proceso de Renovación</option>
              <option value="CANCELADO">Cancelado / Revocado</option>
            </select>
          </div>
        </div>

        <div class="tecnm-card" style="margin-bottom: 1rem; border: 1px solid var(--tecnm-border-color); padding: 0.85rem; border-radius: 8px; background: var(--color-bg-light);">
          <div style="display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap;">
            <div>
              <label class="tecnm-switch-label" style="font-weight: 600; cursor: pointer; display: flex; align-items: center; gap: 0.5rem; margin: 0;">
                <span class="tecnm-switch">
                  <input
                    id="agreementHasExpirationToggle"
                    v-model="form.hasExpirationDate"
                    type="checkbox"
                    :disabled="isSubmitting"
                  />
                  <span class="tecnm-switch-slider"></span>
                </span>
                <span>Activar fecha de caducidad / vencimiento</span>
              </label>
              <small class="tecnm-text-muted" style="display: block; margin-top: 0.35rem;">
                {{ form.hasExpirationDate ? 'El convenio vencerá automáticamente en la fecha indicada.' : 'Convenio de vigencia indefinida (nunca caduca).' }}
              </small>
            </div>

            <div v-if="form.hasExpirationDate" style="min-width: 220px;">
              <label for="agreementExpirationDateInput" class="tecnm-label" style="margin-bottom: 0.25rem; font-size: 0.85rem; font-weight: 600;">
                Fecha de Caducidad (Día/Mes/Año) *
              </label>
              <input
                id="agreementExpirationDateInput"
                v-model="form.expirationDate"
                type="text"
                class="tecnm-form-control"
                placeholder="DD/MM/AAAA (ej. 25/12/2026)"
                maxlength="10"
                required
                :disabled="isSubmitting"
              />
            </div>
          </div>
        </div>

        <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem; margin-bottom: 1rem;">
          <div class="tecnm-form-group">
            <label for="agreementPitCodeSelect" class="tecnm-label">PIT</label>
            <input
              id="agreementPitCodeSelect"
              v-model="form.pitCode"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. 5.1.2, 5.1.3, 5.1.4"
              maxlength="20"
              :disabled="isSubmitting"
            />
          </div>

          <div class="tecnm-form-group">
            <label for="agreementCiaTypeSelect" class="tecnm-label">CIA</label>
            <select
              id="agreementCiaTypeSelect"
              v-model="form.ciaType"
              class="tecnm-form-control"
              :disabled="isSubmitting"
            >
              <option value="USO COMPARTIDO">USO COMPARTIDO</option>
              <option value="DE VINCULACION ENTRE INSTITUTOS">DE VINCULACION ENTRE INSTITUTOS</option>
              <option value="CON IES">CON IES</option>
            </select>
          </div>
        </div>

        <div class="tecnm-form-group" style="border: 1px solid var(--tecnm-border-color); border-radius: 8px; padding: 1rem; background: var(--color-bg-light);">
          <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.5rem;">
            <label class="tecnm-label" style="font-weight: 600; margin-bottom: 0;">
              Empresas Vinculadas al Convenio ({{ form.companies.length }}) *
            </label>
            <small class="tecnm-text-muted">Cada empresa mantiene su Sector y define su Tipo 1 (Alcance)</small>
          </div>

          <div v-if="form.companies.length > 0" style="display: flex; flex-direction: column; gap: 0.5rem; margin-bottom: 0.85rem;">
            <div
              v-for="item in form.companies"
              :key="item.companyId"
              style="display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; background: var(--color-surface-white); padding: 0.5rem 0.75rem; border-radius: 6px; border: 1px solid var(--color-border-medium);"
            >
              <div style="flex: 1; min-width: 0;">
                <div style="font-weight: 600; color: var(--color-text-primary); font-size: 0.9rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;">
                  {{ getCompanyDetailsById(item.companyId).tradeName || getCompanyDetailsById(item.companyId).name }}
                </div>
                <div style="display: flex; gap: 0.4rem; align-items: center; margin-top: 0.2rem;">
                  <span v-if="getCompanyDetailsById(item.companyId).sector" class="tecnm-badge tecnm-badge-secondary" style="font-size: 0.7rem;">
                    Sector: {{ getCompanyDetailsById(item.companyId).sector }}
                  </span>
                  <small v-if="getCompanyDetailsById(item.companyId).rfc" class="tecnm-text-muted" style="font-size: 0.75rem;">
                    RFC: {{ getCompanyDetailsById(item.companyId).rfc }}
                  </small>
                </div>
              </div>

              <div style="display: flex; align-items: center; gap: 0.5rem;">
                <div>
                  <label :for="`scope_${item.companyId}`" style="font-size: 0.75rem; font-weight: 500; display: block; margin-bottom: 0.15rem;">
                    Tipo 1:
                  </label>
                  <select
                    :id="`scope_${item.companyId}`"
                    v-model="item.agreementScope"
                    class="tecnm-form-control"
                    style="font-size: 0.8rem; padding: 0.25rem 0.5rem; height: auto;"
                    :disabled="isSubmitting"
                  >
                    <option value="GENERAL">GENERAL</option>
                    <option value="ESPECÍFICOS">ESPECÍFICOS</option>
                  </select>
                </div>

                <button
                  type="button"
                  class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                  style="margin-top: 1rem; padding: 0.25rem 0.5rem;"
                  title="Quitar empresa de este convenio"
                  :disabled="isSubmitting"
                  @click="emit('removeCompany', item.companyId)"
                >
                  &times;
                </button>
              </div>
            </div>
          </div>
          <div v-else class="tecnm-alert tecnm-alert-warning" style="margin-bottom: 0.75rem; font-size: 0.85rem; padding: 0.5rem 0.75rem;">
            No hay empresas vinculadas. Agregue una o más empresas usando el buscador a continuación.
          </div>

          <div>
            <input
              :value="companyPickerSearch"
              type="text"
              class="tecnm-form-control"
              placeholder="Escriba el nombre o RFC para buscar empresas y vincularlas..."
              style="margin-bottom: 0.5rem; font-size: 0.85rem;"
              @input="emit('update:companyPickerSearch', ($event.target as HTMLInputElement).value)"
            />

            <div style="max-height: 140px; overflow-y: auto; background: var(--color-surface-white); border: 1px solid var(--tecnm-border-color); border-radius: 4px; padding: 0.35rem;">
              <div
                v-for="opt in filteredCompanyOptions"
                :key="opt.id"
                style="display: flex; align-items: center; justify-content: space-between; padding: 0.3rem 0.5rem; border-bottom: 1px solid var(--color-gray-100);"
              >
                <div style="flex: 1; font-size: 0.85rem;">
                  <strong>{{ opt.name }}</strong>
                  <span v-if="opt.sector" style="color: var(--color-text-secondary); font-size: 0.75rem; margin-left: 0.35rem;">({{ opt.sector }})</span>
                  <small v-if="opt.rfc" class="tecnm-text-muted" style="margin-left: 0.35rem;">[{{ opt.rfc }}]</small>
                </div>
                <button
                  type="button"
                  class="tecnm-btn tecnm-btn-sm"
                  :class="isCompanySelectedInAgreement(opt.id) ? 'tecnm-btn-secondary' : 'tecnm-btn-primary'"
                  style="font-size: 0.75rem; padding: 0.2rem 0.5rem;"
                  :disabled="isSubmitting"
                  @click="emit('toggleCompany', opt.id)"
                >
                  {{ isCompanySelectedInAgreement(opt.id) ? '✓ Vinculada' : '+ Vincular' }}
                </button>
              </div>
              <div v-if="filteredCompanyOptions.length === 0" class="tecnm-text-muted" style="font-size: 0.85rem; padding: 0.4rem; text-align: center;">
                No se encontraron empresas con ese término.
              </div>
            </div>
          </div>
        </div>

        <div class="tecnm-modal-footer">
          <button
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            :disabled="isSubmitting"
            @click="emit('close')"
          >
            Cancelar
          </button>
          <button
            type="submit"
            class="tecnm-btn tecnm-btn-primary"
            :disabled="mutationPending || isSubmitting"
          >
            <span v-if="!isSubmitting">{{ isEditMode ? 'Actualizar Convenio' : 'Guardar Convenio' }}</span>
            <span v-else class="login-spinner"></span>
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
