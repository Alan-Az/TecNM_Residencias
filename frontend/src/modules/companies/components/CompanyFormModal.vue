<script setup lang="ts">
import type { CompanyFormState } from '../composables/useCompaniesDirectory'

defineProps<{
  isOpen: boolean
  isEditMode: boolean
  form: CompanyFormState
  formError: string
  isSubmitting: boolean
  mutationPending: boolean
}>()

const emit = defineEmits<{
  close: []
  submit: []
}>()
</script>

<template>
  <div
    v-if="isOpen"
    id="companyModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal-card" style="max-width: 680px;">
      <div class="tecnm-modal-header">
        <h3 id="companyModalTitle" class="tecnm-modal-title">
          {{ isEditMode ? 'Editar Empresa Receptora' : 'Registrar Empresa Receptora' }}
        </h3>
        <button
          id="closeCompanyModalBtn"
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <form :aria-busy="mutationPending" id="companyForm" @submit.prevent="emit('submit')">
        <div
          v-if="formError"
          class="tecnm-alert tecnm-alert-danger"
          style="margin-bottom: 1rem;"
          role="alert"
        >
          <span>{{ formError }}</span>
        </div>

        <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem;">
          <div class="tecnm-form-group">
            <label for="companyNameInput" class="tecnm-label">Nombre de la Empresa *</label>
            <input
              id="companyNameInput"
              v-model="form.name"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. Tecnología e Innovación"
              maxlength="200"
              :disabled="isSubmitting"
              required
            />
          </div>

          <div class="tecnm-form-group">
            <label for="companyTradeNameInput" class="tecnm-label">Nombre Comercial / Siglas</label>
            <input
              id="companyTradeNameInput"
              v-model="form.tradeName"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. TECNOINNOVA o TINO"
              maxlength="150"
              :disabled="isSubmitting"
            />
          </div>
        </div>

        <div style="display: grid; grid-template-columns: 2fr 1fr; gap: 0.75rem;">
          <div class="tecnm-form-group">
            <label for="companyLegalNameInput" class="tecnm-label">Razón Social</label>
            <input
              id="companyLegalNameInput"
              v-model="form.legalName"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. Tecnología e Innovación de México S.A. de C.V."
              maxlength="250"
              :disabled="isSubmitting"
            />
          </div>

          <div class="tecnm-form-group">
            <label for="companyRfcInput" class="tecnm-label">RFC (Opcional)</label>
            <input
              id="companyRfcInput"
              v-model="form.rfc"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. TINO900101ABC"
              maxlength="13"
              style="text-transform: uppercase;"
              :disabled="isSubmitting"
            />
          </div>
        </div>

        <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem;">
          <div class="tecnm-form-group">
            <label for="companySectorInput" class="tecnm-label">Sector</label>
            <select
              id="companySectorInput"
              v-model="form.sector"
              class="tecnm-form-control"
              :disabled="isSubmitting"
            >
              <option value="">-- Seleccionar Sector --</option>
              <option value="Privado">Privado</option>
              <option value="Público">Público</option>
              <option value="Social">Social</option>
              <option value="Educativo">Educativo</option>
            </select>
          </div>

          <div class="tecnm-form-group">
            <label for="companySizeInput" class="tecnm-label">Tamaño de Empresa *</label>
            <select
              id="companySizeInput"
              v-model="form.companySize"
              class="tecnm-form-control"
              :disabled="isSubmitting"
              required
            >
              <option value="">-- Seleccionar Tamaño --</option>
              <option value="Chica">1 - Chica</option>
              <option value="Mediana">2 - Mediana</option>
              <option value="Grande">3 - Grande</option>
            </select>
          </div>
        </div>

        <div style="margin-top: 0.5rem; margin-bottom: 0.75rem; border-top: 1px solid var(--tecnm-border-color); padding-top: 0.75rem;">
          <strong style="display: block; margin-bottom: 0.5rem; color: var(--tecnm-text-primary); font-size: 0.9rem;">
            Dirección de la Empresa (Desglosada)
          </strong>

          <div style="display: grid; grid-template-columns: 2fr 1fr; gap: 0.75rem;">
            <div class="tecnm-form-group">
              <label for="companyStreetInput" class="tecnm-label">Calle</label>
              <input
                id="companyStreetInput"
                v-model="form.street"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. Av. Tecnológico"
                maxlength="150"
                :disabled="isSubmitting"
              />
            </div>
            <div class="tecnm-form-group">
              <label for="companyNumberInput" class="tecnm-label">Número (Ext / Int)</label>
              <input
                id="companyNumberInput"
                v-model="form.number"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. 123 Int. 4"
                maxlength="50"
                :disabled="isSubmitting"
              />
            </div>
          </div>

          <div style="display: grid; grid-template-columns: 2fr 1fr; gap: 0.75rem;">
            <div class="tecnm-form-group">
              <label for="companyColoniaInput" class="tecnm-label">Colonia</label>
              <input
                id="companyColoniaInput"
                v-model="form.colonia"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. Fracc. Los Laureles"
                maxlength="150"
                :disabled="isSubmitting"
              />
            </div>
            <div class="tecnm-form-group">
              <label for="companyPostalCodeInput" class="tecnm-label">Código Postal</label>
              <input
                id="companyPostalCodeInput"
                v-model="form.postalCode"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. 25700"
                maxlength="10"
                :disabled="isSubmitting"
              />
            </div>
          </div>

          <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem;">
            <div class="tecnm-form-group">
              <label for="companyCityInput" class="tecnm-label">Ciudad</label>
              <input
                id="companyCityInput"
                v-model="form.city"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. Monclova"
                maxlength="100"
                :disabled="isSubmitting"
              />
            </div>
            <div class="tecnm-form-group">
              <label for="companyStateInput" class="tecnm-label">Estado</label>
              <input
                id="companyStateInput"
                v-model="form.state"
                type="text"
                class="tecnm-form-control"
                placeholder="Ej. Coahuila"
                maxlength="100"
                :disabled="isSubmitting"
              />
            </div>
          </div>
        </div>

        <div style="margin-top: 0.5rem; border-top: 1px solid var(--tecnm-border-color); padding-top: 0.75rem;">
          <strong style="display: block; margin-bottom: 0.5rem; color: var(--tecnm-text-primary); font-size: 0.9rem;">
            Contacto Principal
          </strong>

          <div class="tecnm-form-group">
            <label for="companyContactNameInput" class="tecnm-label">Nombre del Contacto *</label>
            <input
              id="companyContactNameInput"
              v-model="form.contactName"
              type="text"
              class="tecnm-form-control"
              placeholder="Ej. Ing. Roberto García"
              maxlength="150"
              :disabled="isSubmitting"
              required
            />
          </div>

          <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem;">
            <div class="tecnm-form-group">
              <label for="companyContactEmailInput" class="tecnm-label">Correo Electrónico *</label>
              <input
                id="companyContactEmailInput"
                v-model="form.contactEmail"
                type="email"
                class="tecnm-form-control"
                placeholder="contacto@empresa.com"
                maxlength="150"
                :disabled="isSubmitting"
                required
              />
            </div>

            <div class="tecnm-form-group">
              <label for="companyContactPhoneInput" class="tecnm-label">Teléfono de Contacto</label>
              <input
                id="companyContactPhoneInput"
                v-model="form.contactPhone"
                type="tel"
                class="tecnm-form-control"
                placeholder="Ej. 866-123-4567"
                maxlength="30"
                :disabled="isSubmitting"
              />
            </div>
          </div>
        </div>

        <div class="tecnm-modal-footer">
          <button
            id="cancelCompanyModalBtn"
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            :disabled="isSubmitting"
            @click="emit('close')"
          >
            Cancelar
          </button>
          <button
            id="submitCompanyBtn"
            type="submit"
            class="tecnm-btn tecnm-btn-primary"
            :disabled="mutationPending || isSubmitting"
          >
            <span v-if="!isSubmitting">Guardar Empresa</span>
            <span v-else class="login-spinner"></span>
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
