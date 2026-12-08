<script setup lang="ts">
import {
  formatTecNMDate,
  isDeadlinePassed,
  getDeadlineTag,
} from '@/modules/dashboard/composables/useDashboard'

defineProps<{
  studentDeadlinesInfo: any
  latestStudentProject: any
  hasCancelledProjects: boolean
  isAccreditationProject: boolean
  isAccreditationActive: boolean
  isAccreditationReturned: boolean
  isAccreditationUnderReview: boolean
  isAccreditationCompleted: boolean
  isAccreditationDenied: boolean
  accreditationStatusLabel: string
  accreditationStatusBadgeClass: string
  projectStepInfo: any
}>()

const emit = defineEmits<{
  'open-accreditation': [resubmit: boolean]
}>()
</script>

<template>
  <!-- Banner de Bloqueo por Vencimiento de Fechas Límite -->
  <div
    v-if="studentDeadlinesInfo?.isDocumentBlocked && !isAccreditationProject"
    class="tecnm-card tecnm-mb-3"
    style="border-left: 5px solid var(--color-danger-strong); background: var(--color-danger-bg);"
  >
    <div class="tecnm-card-body" style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 1rem;">
      <div>
        <div style="display: flex; align-items: center; gap: 0.5rem; color: var(--color-danger-text);">
          <svg xmlns="http://www.w3.org/2000/svg" width="22" height="22" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
            <path stroke-linecap="round" stroke-linejoin="round" d="M12 9v3.75m-9.303 3.376c-.866 1.5.217 3.374 1.948 3.374h14.71c1.73 0 2.813-1.874 1.948-3.374L13.949 3.378c-.866-1.5-3.032-1.5-3.898 0L2.697 16.126ZM12 15.75h.007v.008H12v-.008Z" />
          </svg>
          <strong style="font-size: 1.05rem;">Acciones Restringidas: Fecha Límite Vencida</strong>
        </div>
        <p style="margin: 0.4rem 0 0 0; color: var(--color-danger-text); font-size: 0.9rem;">
          {{ studentDeadlinesInfo?.blockedReason || 'La fecha límite de entrega de formatos obligatorios ha vencido. Sus operaciones en la plataforma están restringidas únicamente a la entrega de la documentación requerida.' }}
        </p>
      </div>
      <router-link to="/documents" class="tecnm-btn tecnm-btn-primary">
        Subir Formato Requerido &rarr;
      </router-link>
    </div>
  </div>

  <!-- Card de Fechas Límite y Estado de Formatos Obligatorios (29 y 30) -->
  <div v-if="studentDeadlinesInfo?.isEligibleForFormatDeadlines && !isAccreditationProject" class="tecnm-card tecnm-mb-3">
    <div class="tecnm-card-header" style="display: flex; justify-content: space-between; align-items: center;">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon tecnm-header-icon--gold" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M6.75 3v2.25M17.25 3v2.253 3.75m3 0a1.5 1.5 0 0 1-1.5 1.5H5.25a1.5 1.5 0 0 1-1.5-1.5m16.5 0v11.25a2.25 2.25 0 0 1-2.25 2.25H5.25a2.25 2.25 0 0 1-2.25-2.25V6.75m16.5 0v3.75m-16.5-3.75h16.5" />
        </svg>
        <h3 class="tecnm-card-title">Calendario de Formatos Obligatorios (29 y 30)</h3>
      </div>
      <span class="tecnm-badge" :class="studentDeadlinesInfo?.isDocumentBlocked ? 'tecnm-badge-danger' : 'tecnm-badge-info'">
        {{ studentDeadlinesInfo?.isDocumentBlocked ? 'Entrega Retrasada' : 'En Plazo Oficial' }}
      </span>
    </div>
    <div class="tecnm-card-body">
      <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(280px, 1fr)); gap: 1rem;">
        <div style="border: 1px solid var(--tecnm-gray-200); border-radius: var(--tecnm-radius-md); padding: 1rem; background: var(--color-surface-white);">
          <div style="display: flex; justify-content: space-between; align-items: flex-start; margin-bottom: 0.5rem;">
            <div>
              <strong style="color: var(--tecnm-blue-primary); font-size: 1rem;">Formato 29 (Primer Seguimiento)</strong>
              <div style="font-size: 0.8rem; color: var(--tecnm-gray-600); margin-top: 0.2rem;">Primera entrega individual obligatoria</div>
            </div>
            <span
              class="tecnm-badge"
              :class="studentDeadlinesInfo?.formato29Status === 'approved' ? 'tecnm-badge-success' : (studentDeadlinesInfo?.formato29Status === 'rejected' ? 'tecnm-badge-danger' : (studentDeadlinesInfo?.formato29Status === 'under_review' || studentDeadlinesInfo?.formato29Status === 'uploaded' ? 'tecnm-badge-info' : 'tecnm-badge-secondary'))"
            >
              {{ studentDeadlinesInfo?.formato29Status === 'approved' ? 'Aprobado por Coordinación' : (studentDeadlinesInfo?.formato29Status === 'rejected' ? 'Corrección Requerida' : (studentDeadlinesInfo?.formato29Status === 'under_review' || studentDeadlinesInfo?.formato29Status === 'uploaded' ? 'En Revisión' : 'Pendiente de Carga')) }}
            </span>
          </div>
          <div style="margin-top: 0.75rem; font-size: 0.875rem;">
            <div><strong>Fecha Límite:</strong> {{ formatTecNMDate(studentDeadlinesInfo?.formato29Deadline) }}</div>
            <div style="margin-top: 0.25rem;">
              <span
                class="tecnm-badge tecnm-badge-sm"
                :class="isDeadlinePassed(studentDeadlinesInfo?.formato29Deadline) && studentDeadlinesInfo?.formato29Status !== 'approved' ? 'tecnm-badge-danger' : 'tecnm-badge-outline'"
              >
                {{ studentDeadlinesInfo?.formato29Status === 'approved' ? 'Cumplido con éxito' : getDeadlineTag(studentDeadlinesInfo?.formato29Deadline) }}
              </span>
            </div>
            <div v-if="studentDeadlinesInfo?.formato29RejectionReason" style="margin-top: 0.5rem; color: var(--color-danger-text); font-size: 0.825rem;">
              <strong>Observación:</strong> {{ studentDeadlinesInfo?.formato29RejectionReason }}
            </div>
          </div>
        </div>

        <div style="border: 1px solid var(--tecnm-gray-200); border-radius: var(--tecnm-radius-md); padding: 1rem; background: var(--color-surface-white);">
          <div style="display: flex; justify-content: space-between; align-items: flex-start; margin-bottom: 0.5rem;">
            <div>
              <strong style="color: var(--tecnm-blue-primary); font-size: 1rem;">Formatos 29 (Segunda Entrega) y 30</strong>
              <div style="font-size: 0.8rem; color: var(--tecnm-gray-600); margin-top: 0.2rem;">Evaluación final y segundo seguimiento</div>
            </div>
            <span
              class="tecnm-badge"
              :class="studentDeadlinesInfo?.formato30Status === 'approved' && studentDeadlinesInfo?.formato29V2Status === 'approved' ? 'tecnm-badge-success' : (!studentDeadlinesInfo?.canUploadSecondPhase ? 'tecnm-badge-secondary' : 'tecnm-badge-warning')"
            >
              {{ !studentDeadlinesInfo?.canUploadSecondPhase ? 'Bloqueado (Falta Formato 29)' : (studentDeadlinesInfo?.formato30Status === 'approved' ? 'Aprobados' : 'Habilitado para Carga') }}
            </span>
          </div>
          <div style="margin-top: 0.75rem; font-size: 0.875rem;">
            <div><strong>Fecha Límite:</strong> {{ formatTecNMDate(studentDeadlinesInfo?.formato30Deadline) }}</div>
            <div style="margin-top: 0.25rem;">
              <span
                class="tecnm-badge tecnm-badge-sm"
                :class="isDeadlinePassed(studentDeadlinesInfo?.formato30Deadline) && studentDeadlinesInfo?.formato30Status !== 'approved' ? 'tecnm-badge-danger' : 'tecnm-badge-outline'"
              >
                {{ studentDeadlinesInfo?.formato30Status === 'approved' ? 'Cumplido con éxito' : getDeadlineTag(studentDeadlinesInfo?.formato30Deadline) }}
              </span>
            </div>
            <div v-if="!studentDeadlinesInfo?.canUploadSecondPhase" style="margin-top: 0.5rem; color: var(--tecnm-gray-600); font-size: 0.825rem; font-style: italic;">
              * Requiere validación y aprobación del primer Formato 29 por parte de la Coordinación.
            </div>
          </div>
        </div>
      </div>
    </div>
  </div>

  <!-- Mensaje Informativo Previo -->
  <div
    v-else-if="studentDeadlinesInfo && !studentDeadlinesInfo.isEligibleForFormatDeadlines && !isAccreditationProject"
    class="tecnm-card tecnm-mb-3"
    style="border-left: 4px solid var(--tecnm-blue-primary); background: var(--color-bg-light);"
  >
    <div class="tecnm-card-body" style="display: flex; align-items: center; gap: 0.75rem;">
      <svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8" style="color: var(--tecnm-blue-primary); flex-shrink: 0;">
        <path stroke-linecap="round" stroke-linejoin="round" d="m11.25 11.25.041-.02a.75.75 0 0 1 1.063.852l-.708 2.836a.75.75 0 0 0 1.063.853l.041-.021M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9-3.75h.008v.008H12V8.25Z" />
      </svg>
      <div>
        <strong style="color: var(--tecnm-blue-primary); font-size: 0.95rem;">Calendario de Formatos de Residencia</strong>
        <p style="margin: 0.25rem 0 0 0; color: var(--tecnm-gray-700); font-size: 0.875rem;">
          Las fechas límite para entrega de los formatos de seguimiento (Formato 29 y 30) se activarán una vez que tu Anteproyecto y Carta de Aceptación hayan sido revisados y formalmente aprobados.
        </p>
      </div>
    </div>
  </div>

  <!-- CARD ESPECIAL: Acreditación InnovaTecNM Nacional -->
  <div v-if="isAccreditationProject" class="tecnm-card tecnm-mb-3">
    <div class="tecnm-card-header">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M16.5 18.75h-9m9 0a3 3 0 0 1 3 3h-15a3 3 0 0 1 3-3m9 0v-3.375c0-.621-.503-1.125-1.125-1.125h-.871M7.5 18.75v-3.375c0-.621.504-1.125 1.125-1.125h.872m5.007 0H9.496m5.007 0V5.625c0-.621-.504-1.125-1.125-1.125H9.496c-.621 0-1.125.504-1.125 1.125v6.75" />
        </svg>
        <h3 class="tecnm-card-title">Acreditación por InnovaTecNM Nacional</h3>
      </div>
      <span class="tecnm-badge" :class="accreditationStatusBadgeClass">
        {{ accreditationStatusLabel }}
      </span>
    </div>
    <div class="tecnm-card-body">
      <div class="tecnm-mb-3">
        <span class="tecnm-field-label">Modalidad de Residencia:</span>
        <span class="tecnm-field-value-emphasis">InnovaTecNM a Nivel Nacional</span>
        <div class="tecnm-mt-2">
          <span class="tecnm-field-label">Proyecto / Solución:</span>
          <div class="tecnm-field-value-box">{{ latestStudentProject?.title }}</div>
        </div>
      </div>

      <div v-if="isAccreditationReturned" class="tecnm-alert tecnm-alert-warning tecnm-mb-3">
        <div class="tecnm-d-flex tecnm-justify-between tecnm-align-center tecnm-flex-wrap tecnm-gap-2">
          <div>
            <strong>Correcciones Requeridas por la Jefatura de Carrera:</strong>
            <p class="tecnm-mt-1 tecnm-mb-0">{{ latestStudentProject?.reviewComments }}</p>
          </div>
          <button type="button" class="tecnm-btn tecnm-btn-primary tecnm-btn-sm" @click="emit('open-accreditation', true)">
            Sustituir Constancia Corregida &rarr;
          </button>
        </div>
      </div>

      <div v-else-if="isAccreditationUnderReview" class="tecnm-alert tecnm-alert-info tecnm-mb-3">
        <strong>Constancia en Proceso de Dictamen:</strong>
        <p class="tecnm-mt-1 tecnm-mb-0">
          Tu constancia oficial de <strong>InnovaTecNM Nacional</strong> ha sido recibida y se encuentra en revisión por la Jefatura de Carrera.
          Las opciones de anteproyecto ordinario y entrega de formatos permanecen bloqueadas mientras se evalúa tu documento. Al ser validado, tu residencia se liberará automáticamente al 100%.
        </p>
      </div>

      <div v-else-if="isAccreditationCompleted" class="tecnm-alert tecnm-alert-success tecnm-mb-3">
        <strong>¡Felicidades! Residencia Profesional Acreditada y Liberada al 100%:</strong>
        <p class="tecnm-mt-1 tecnm-mb-0">
          Tu constancia de <strong>InnovaTecNM Nacional</strong> fue validada exitosamente. Tu expediente cuenta con las calificaciones oficiales aprobatorias (100%). No requieres carta de aceptación ni formatos ordinarios adicionales.
        </p>
      </div>

      <div v-else-if="isAccreditationDenied" class="tecnm-alert tecnm-alert-danger tecnm-mb-3">
        <strong>Acreditación No Aprobada:</strong>
        <p class="tecnm-mt-1 tecnm-mb-0">
          Tu solicitud de acreditación por InnovaTecNM Nacional no fue aprobada por la Jefatura de Carrera.
          <span v-if="latestStudentProject?.reviewComments"> Motivo: <em>{{ latestStudentProject.reviewComments }}</em>.</span>
          Se han reactivado automáticamente las opciones para que puedas registrar tu anteproyecto de residencia ordinario o volver a tramitarlo.
        </p>
      </div>

      <div class="tecnm-d-flex tecnm-gap-2 tecnm-flex-wrap">
        <router-link to="/documents" class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm">Expediente Digital</router-link>
      </div>
    </div>
  </div>

  <!-- Aviso si el anteproyecto anterior fue cancelado -->
  <div v-if="hasCancelledProjects && !latestStudentProject" class="tecnm-alert tecnm-alert-warning tecnm-mb-3">
    <span><strong>Aviso de Trámite:</strong> Tu solicitud de anteproyecto anterior fue cancelada o dada de baja. Tu expediente se encuentra liberado para registrar una nueva propuesta de anteproyecto o tramitar tu residencia mediante InnovaTecNM Nacional.</span>
  </div>

  <!-- Banner Opción Acreditación InnovaTecNM Nacional -->
  <div v-if="!latestStudentProject || (latestStudentProject.status === 'draft' && !isAccreditationProject) || isAccreditationDenied" class="tecnm-card tecnm-mb-3">
    <div class="tecnm-card-body tecnm-d-flex tecnm-justify-between tecnm-align-center tecnm-flex-wrap tecnm-gap-2">
      <div>
        <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2 tecnm-mb-1">
          <span class="tecnm-badge tecnm-badge--gold">Acreditación Directa</span>
          <strong>¿Acreditaste tu Residencia mediante InnovaTecNM a nivel nacional?</strong>
        </div>
        <p class="tecnm-form-hint tecnm-mb-0">
          Puedes omitir el anteproyecto ordinario y la asignación de asesor docente. Sube tu constancia oficial de InnovaTecNM Nacional para que la Jefatura de Carrera valide y libere tu residencia con calificación de 100%.
        </p>
      </div>
      <button type="button" class="tecnm-btn tecnm-btn-primary" @click="emit('open-accreditation', false)">
        Tramitar por InnovaTecNM Nacional &rarr;
      </button>
    </div>
  </div>

  <!-- Stepper de Avance del Anteproyecto Tradicional -->
  <div v-if="projectStepInfo && !isAccreditationActive" class="tecnm-card">
    <div class="tecnm-card-header">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" />
        </svg>
        <h3 class="tecnm-card-title">Trayectoria de tu Residencia Profesional</h3>
      </div>
      <router-link to="/projects/proposal" class="tecnm-link-action">Ver Propuesta &rarr;</router-link>
    </div>
    <div class="tecnm-card-body">
      <div class="tecnm-stepper">
        <div class="tecnm-step" :class="{ 'is-completed': projectStepInfo.step1.completed, 'is-active': projectStepInfo.step1.active }">
          <div class="tecnm-step-circle">1</div>
          <div class="tecnm-step-label">{{ projectStepInfo.step1.label }}</div>
        </div>
        <div class="tecnm-step-line" :class="{ 'is-completed': projectStepInfo.line1 }"></div>
        <div class="tecnm-step" :class="{ 'is-completed': projectStepInfo.step2.completed, 'is-active': projectStepInfo.step2.active, 'is-warning': projectStepInfo.step2.warning }">
          <div class="tecnm-step-circle">2</div>
          <div class="tecnm-step-label">{{ projectStepInfo.step2.label }}</div>
        </div>
        <div class="tecnm-step-line" :class="{ 'is-completed': projectStepInfo.line2 }"></div>
        <div class="tecnm-step" :class="{ 'is-completed': projectStepInfo.step3.completed, 'is-active': projectStepInfo.step3.active }">
          <div class="tecnm-step-circle">3</div>
          <div class="tecnm-step-label">{{ projectStepInfo.step3.label }}</div>
        </div>
        <div class="tecnm-step-line" :class="{ 'is-completed': projectStepInfo.line3 }"></div>
        <div class="tecnm-step" :class="{ 'is-completed': projectStepInfo.step4.completed, 'is-active': projectStepInfo.step4.active }">
          <div class="tecnm-step-circle">4</div>
          <div class="tecnm-step-label">{{ projectStepInfo.step4.label }}</div>
        </div>
      </div>
    </div>
  </div>

  <!-- Card de Formatos Oficiales TecNM -->
  <div v-if="!isAccreditationActive" class="tecnm-card" style="margin-top: 1.5rem;">
    <div class="tecnm-card-header">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
        </svg>
        <h3 class="tecnm-card-title">Formatos Oficiales de Residencia Profesional</h3>
      </div>
      <router-link to="/documents" class="tecnm-link-action">Expediente Digital &rarr;</router-link>
    </div>

    <div class="tecnm-card-body tecnm-p-0">
      <div class="tecnm-format-list">
        <router-link to="/documents" class="tecnm-format-item">
          <div class="tecnm-format-icon">
            <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m2.25 0H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z" />
            </svg>
          </div>
          <div class="tecnm-format-info">
            <strong>Anexo XXIX - Carta de Aceptación</strong>
            <div class="tecnm-text-sub">Formato oficial expedido por la empresa receptora</div>
          </div>
          <span class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm">Ver Módulo &rarr;</span>
        </router-link>

        <router-link to="/activities/schedule" class="tecnm-format-item">
          <div class="tecnm-format-icon">
            <svg xmlns="http://www.w3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" d="M6.75 3v2.25M17.25 3v2.25M3 18.75V7.5a2.25 2.25 0 0 1 2.25-2.25h13.5A2.25 2.25 0 0 1 21 7.5v11.25m-18 0A2.25 2.25 0 0 0 5.25 21h13.5A2.25 2.25 0 0 0 21 18.75m-18 0v-7.5A2.25 2.25 0 0 1 5.25 9h13.5A2.25 2.25 0 0 1 21 11.25v7.5" />
            </svg>
          </div>
          <div class="tecnm-format-info">
            <strong>Cronograma de Actividades (26 Semanas)</strong>
            <div class="tecnm-text-sub">Plan de trabajo y registro semanal de avance</div>
          </div>
          <span class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm">Ir al Cronograma &rarr;</span>
        </router-link>
      </div>
    </div>
  </div>
</template>
