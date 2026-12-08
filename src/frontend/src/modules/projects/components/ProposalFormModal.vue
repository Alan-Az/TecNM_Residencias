<script setup lang="ts">
import TecnmAutocomplete from '@/shared/components/TecnmAutocomplete.vue'
import type { ProposalFormState } from '../composables/useProjectProposals'

defineProps<{
  isOpen: boolean
  isEditMode: boolean
  isStaff: boolean
  isStudentRole: boolean
  form: ProposalFormState
  formError: string
  isSubmitting: boolean
  mutationPending: boolean
  initialStudent: Record<string, any> | null
  initialCompany: Record<string, any> | null
  assignedAdvisorName: string
}>()

const emit = defineEmits<{
  close: []
  submit: []
  addObjective: []
  removeObjective: [index: number]
}>()
</script>

<template>
  <div
    v-if="isOpen"
    id="createProposalModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal-card modal-card-wide">
      <div class="tecnm-modal-header">
        <h3 id="createProposalModalTitle" class="tecnm-modal-title">
          {{ isEditMode ? 'Editar Solicitud de Anteproyecto' : 'Registrar Nueva Solicitud de Anteproyecto' }}
        </h3>
        <button
          id="closeProposalModalBtn"
          type="button"
          class="tecnm-modal-close"
          aria-label="Cerrar"
          @click="emit('close')"
        >
          &times;
        </button>
      </div>

      <form :aria-busy="mutationPending" id="proposalForm" @submit.prevent="emit('submit')">
        <div
          v-if="formError"
          class="tecnm-alert tecnm-alert-danger"
          style="margin-bottom: 1rem;"
          role="alert"
        >
          <span>{{ formError }}</span>
        </div>

        <div
          v-if="isStaff && !isStudentRole"
          id="adminStudentGroup"
          class="tecnm-form-group"
        >
          <label for="adminStudentId" class="tecnm-label">
            Estudiante Destinatario * <span class="tecnm-text-muted">(Administración asigna el anteproyecto a un alumno)</span>
          </label>
          <div id="studentAutocompleteWrapper">
            <TecnmAutocomplete
              v-model="form.studentId"
              endpoint="/v1/students"
              global-search-source="STUDENTS"
              placeholder="Buscar estudiante por nombre o no. control..."
              :initial-item="initialStudent || undefined"
            />
          </div>
        </div>

        <div class="tecnm-form-group">
          <label for="companyId" class="tecnm-label">Empresa Receptora *</label>
          <div id="companyAutocompleteWrapper">
            <TecnmAutocomplete
              v-model="form.companyId"
              endpoint="/v1/companies"
              global-search-source="COMPANIES"
              placeholder="Buscar empresa por nombre o RFC..."
              :initial-item="initialCompany || undefined"
            />
          </div>
        </div>

        <div class="tecnm-form-group">
          <label class="tecnm-label">Asesor Académico</label>
          <div
            v-if="assignedAdvisorName"
            class="tecnm-d-flex tecnm-align-center tecnm-gap-2"
            style="display: flex; align-items: center; gap: 0.75rem; padding: 0.75rem 1rem; background-color: var(--color-bg-light); border: 1px solid var(--tecnm-border-color); border-radius: 0.375rem;"
          >
            <span class="tecnm-badge tecnm-badge-success" style="font-size: 0.8rem;">Asignado por Jefatura</span>
            <strong style="color: var(--tecnm-text-primary); font-size: 0.95rem;">{{ assignedAdvisorName }}</strong>
          </div>
          <div
            v-else
            class="tecnm-d-flex tecnm-align-center tecnm-gap-2"
            style="display: flex; align-items: center; gap: 0.75rem; padding: 0.75rem 1rem; background-color: var(--color-warning-bg); border: 1px solid var(--color-warning-badge); border-radius: 0.375rem;"
          >
            <span class="tecnm-badge tecnm-badge-warning" style="font-size: 0.8rem;">Pendiente</span>
            <span style="color: var(--color-warning-text); font-size: 0.875rem;">Tu Asesor Académico será asignado formalmente por la Jefatura de Carrera.</span>
          </div>
        </div>

        <div class="tecnm-form-group">
          <label for="title" class="tecnm-label">Título del Proyecto *</label>
          <input
            id="title"
            v-model="form.title"
            type="text"
            class="tecnm-form-control"
            placeholder="Ej. Sistema de Control de Inventarios Tecnológicos"
            maxlength="250"
            :disabled="isSubmitting"
            required
          />
        </div>

        <div class="tecnm-form-group">
          <label for="projectType" class="tecnm-label">Tipo de Proyecto</label>
          <input
            id="projectType"
            v-model="form.projectType"
            type="text"
            class="tecnm-form-control"
            placeholder="Ej. Desarrollo Tecnológico, Investigación, etc."
            maxlength="100"
            :disabled="isSubmitting"
          />
        </div>

        <div class="tecnm-form-group">
          <label for="problemStatement" class="tecnm-label">Planteamiento del Problema *</label>
          <textarea
            id="problemStatement"
            v-model="form.problemStatement"
            class="tecnm-form-control"
            rows="3"
            placeholder="Describa detalladamente el problema a resolver..."
            :disabled="isSubmitting"
            required
          ></textarea>
        </div>

        <div class="tecnm-form-group">
          <label for="justification" class="tecnm-label">Justificación *</label>
          <textarea
            id="justification"
            v-model="form.justification"
            class="tecnm-form-control"
            rows="3"
            placeholder="Explique el impacto, viabilidad y relevancia técnica de la residencia..."
            :disabled="isSubmitting"
            required
          ></textarea>
        </div>

        <div class="tecnm-form-group">
          <label for="generalObjective" class="tecnm-label">Objetivo General *</label>
          <textarea
            id="generalObjective"
            v-model="form.generalObjective"
            class="tecnm-form-control"
            rows="2"
            placeholder="Defina el objetivo general que engloba el proyecto..."
            :disabled="isSubmitting"
            required
          ></textarea>
        </div>

        <div class="tecnm-form-group">
          <label class="tecnm-label">Objetivos Específicos *</label>
          <div id="objectivesContainer">
            <div
              v-for="(_, idx) in form.objectives"
              :key="idx"
              class="objective-row"
            >
              <input
                v-model="form.objectives[idx]"
                type="text"
                class="tecnm-form-control"
                :placeholder="`Objetivo específico #${idx + 1}`"
                :disabled="isSubmitting"
                required
              />
              <button
                v-if="form.objectives.length > 1"
                type="button"
                class="tecnm-btn tecnm-btn-danger tecnm-btn-sm"
                :disabled="isSubmitting"
                @click="emit('removeObjective', idx)"
              >
                &times;
              </button>
            </div>
          </div>
          <button
            type="button"
            class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
            style="margin-top: 0.5rem;"
            :disabled="isSubmitting"
            @click="emit('addObjective')"
          >
            + Agregar Objetivo Específico
          </button>
        </div>

        <div class="tecnm-modal-footer">
          <button
            id="cancelProposalModalBtn"
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            :disabled="isSubmitting"
            @click="emit('close')"
          >
            Cancelar
          </button>
          <button
            id="submitProposalBtn"
            type="submit"
            class="tecnm-btn tecnm-btn-primary"
            :disabled="mutationPending || isSubmitting"
          >
            <span v-if="!isSubmitting">{{ isEditMode ? 'Actualizar Anteproyecto' : 'Guardar Borrador' }}</span>
            <span v-else class="login-spinner"></span>
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
