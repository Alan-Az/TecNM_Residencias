<script setup lang="ts">
const EXCEL_COLUMNS = [
  { name: 'Nombre', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Texto (Nombre público u oficial)', example: 'Altos Hornos de México', highlight: '' },
  { name: 'RazonSocial', badge: 'Opcional', badgeClass: 'tecnm-badge-secondary', format: 'Texto (Razón fiscal completa)', example: 'Altos Hornos de México S.A.B. de C.V.', highlight: '' },
  { name: 'NombreComercial', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Texto (Siglas o marca)', example: 'AHMSA', highlight: '' },
  { name: 'RFC', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: '12 chars (moral) o 13 chars (física)', example: 'AHM441231AB1', highlight: '' },
  { name: 'Sector', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Privado, Público, Social, Educativo', example: 'Privado', highlight: '' },
  { name: 'Tamaño', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Número 1-3 (1=Chica, 2=Mediana, 3=Grande)', example: '2 (o Mediana)', highlight: 'var(--color-warning-bg)' },
  { name: 'Calle', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Nombre de la vialidad', example: 'Prolongación Juárez', highlight: '' },
  { name: 'Numero', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Texto o número (exterior/int)', example: 's/n o 1200', highlight: '' },
  { name: 'Colonia', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Colonia o parque industrial', example: 'Parque Industrial Monclova', highlight: '' },
  { name: 'Ciudad', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Municipio / Ciudad', example: 'Monclova', highlight: '' },
  { name: 'Estado', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Entidad federativa', example: 'Coahuila', highlight: '' },
  { name: 'CodigoPostal', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: '5 dígitos numéricos', example: '25700', highlight: '' },
  { name: 'NombreContacto', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Contacto oficial de vinculación', example: 'Ing. Carlos Mendoza Silva', highlight: '' },
  { name: 'CorreoContacto', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Email válido con @ y punto', example: 'cmendoza@ahmsa.com', highlight: '' },
  { name: 'TeléfonoContacto', badge: 'Sí', badgeClass: 'tecnm-badge-danger', format: 'Teléfono con lada', example: '866-649-3000', highlight: '' },
  { name: 'NumeroConvenio', badge: 'Condicional', badgeClass: 'tecnm-badge-warning', format: 'ID archivo / carpeta (vacío = sin convenio)', example: 'CV-2025-01', highlight: 'var(--color-info-bg)' },
  { name: 'FechaCaducidad', badge: 'Opcional', badgeClass: 'tecnm-badge-secondary', format: 'DD/MM/AAAA (vacío = Indefinido)', example: '31/12/2026', highlight: 'var(--color-info-bg)' },
  { name: 'EstadoProceso', badge: 'Opcional', badgeClass: 'tecnm-badge-secondary', format: 'EN_RENOVACION, CANCELADO, o vacío', example: 'EN_RENOVACION', highlight: 'var(--color-info-bg)' },
  { name: 'AlcanceConvenio', badge: 'Condicional', badgeClass: 'tecnm-badge-warning', format: 'GENERAL o ESPECIFICOS', example: 'GENERAL', highlight: 'var(--color-info-bg)' },
  { name: 'ClavePIT', badge: 'Condicional', badgeClass: 'tecnm-badge-warning', format: 'Código PIT oficial', example: '5.1.2', highlight: 'var(--color-info-bg)' },
  { name: 'TipoCIA', badge: 'Condicional', badgeClass: 'tecnm-badge-warning', format: 'USO COMPARTIDO, CON IES, etc.', example: 'USO COMPARTIDO', highlight: 'var(--color-info-bg)' },
]

defineProps<{
  isOpen: boolean
  importError: string
  importResult: Record<string, any> | null
  importFile: File | null
  isImporting: boolean
  mutationPending: boolean
}>()

const emit = defineEmits<{
  close: []
  submit: []
  downloadTemplate: []
  fileChange: [event: Event]
}>()
</script>

<template>
  <div
    v-if="isOpen"
    id="importCompanyModal"
    class="modal-backdrop active"
    role="dialog"
    aria-modal="true"
    @click.self="emit('close')"
  >
    <div class="modal-card modal-card-wide" style="max-width: 880px;">
      <div class="tecnm-modal-header">
        <h3 class="tecnm-modal-title">Importar Empresas desde Archivo Excel</h3>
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
          v-if="importError"
          class="tecnm-alert tecnm-alert-danger"
          style="margin-bottom: 1rem;"
          role="alert"
        >
          <span>{{ importError }}</span>
        </div>

        <div
          v-if="importResult"
          class="tecnm-alert tecnm-alert-success"
          style="margin-bottom: 1rem;"
        >
          <p><strong>Resultado del Procesamiento:</strong></p>
          <ul style="margin: 0.5rem 0 0 1.25rem; font-size: 0.875rem;">
            <li>Filas leídas: {{ importResult.totalRows }}</li>
            <li>Empresas procesadas: {{ importResult.successCount }}</li>
            <li>Omitidas (sin cambios): {{ importResult.skippedCount }}</li>
          </ul>
        </div>

        <div style="display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; margin-bottom: 1rem; padding: 0.75rem 1rem; background: var(--color-bg-light); border: 1px solid var(--color-border); border-radius: 8px;">
          <div>
            <strong style="color: var(--color-text-primary); font-size: 0.95rem; display: block;">Plantilla Oficial de Importación (.xlsx)</strong>
            <span class="tecnm-text-muted" style="font-size: 0.82rem;">
              Descargue el formato oficial con los 20 encabezados exactos para empresas y convenios vinculados.
            </span>
          </div>
          <button
            type="button"
            class="tecnm-btn tecnm-btn-primary tecnm-btn-sm"
            @click="emit('downloadTemplate')"
          >
            <svg xmlns="http://www.w3.org/2000/svg" width="15" height="15" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2" style="margin-right: 0.35rem;">
              <path stroke-linecap="round" stroke-linejoin="round" d="M3 16.5v2.25A2.25 2.25 0 0 0 5.25 21h13.5A2.25 2.25 0 0 0 21 18.75V16.5M7.5 12 12 16.5m0 0L16.5 12M12 16.5V3" />
            </svg>
            Descargar Plantilla Oficial
          </button>
        </div>

        <div style="margin-bottom: 1.25rem; border: 1px solid var(--color-border-medium); border-radius: 8px; background: var(--color-surface-white); padding: 0.85rem;">
          <div style="display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.5rem;">
            <strong style="font-size: 0.88rem; color: var(--color-text-primary); display: flex; align-items: center; gap: 0.35rem;">
              Guía de Datos Esperados por Columna
            </strong>
            <span class="tecnm-badge tecnm-badge-info" style="font-size: 0.7rem;">Reglas de Validación</span>
          </div>

          <div style="font-size: 0.8rem; color: var(--color-gray-600); margin-bottom: 0.65rem; line-height: 1.45;">
            • <strong>Empresa (15 columnas)</strong>: Todos los datos de la empresa son obligatorios salvo <em>RazonSocial</em>. El RFC debe tener 12 o 13 caracteres.<br />
            • <strong>Tamaño de Empresa (Obligatorio)</strong>: Se indica numéricamente del 1 al 3 (<strong><code>1</code></strong> = Chica, <strong><code>2</code></strong> = Mediana, <strong><code>3</code></strong> = Grande).<br />
            • <strong>Convenio (6 columnas)</strong>: Si escribe <em>NumeroConvenio</em>, son requeridos <em>AlcanceConvenio</em> (GENERAL o ESPECIFICOS), <em>ClavePIT</em> y <em>TipoCIA</em>.<br />
            • <strong>Vigencia</strong>: <em>FechaCaducidad</em> en <code>DD/MM/AAAA</code> (vacío = Vigencia Indefinida).
          </div>

          <div style="max-height: 220px; overflow-y: auto; border: 1px solid var(--color-border); border-radius: 6px;">
            <table class="tecnm-table tecnm-table-striped" style="font-size: 0.78rem; margin: 0;">
              <thead>
                <tr style="background: var(--color-header-bg); color: var(--color-text-inverse);">
                  <th style="padding: 0.35rem 0.5rem; position: sticky; top: 0; z-index: 2;">Columna en Excel</th>
                  <th style="padding: 0.35rem 0.5rem; position: sticky; top: 0; z-index: 2;">Obligatorio</th>
                  <th style="padding: 0.35rem 0.5rem; position: sticky; top: 0; z-index: 2;">Tipo de Dato / Formato</th>
                  <th style="padding: 0.35rem 0.5rem; position: sticky; top: 0; z-index: 2;">Ejemplo Válido</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="col in EXCEL_COLUMNS" :key="col.name" :style="col.highlight ? { background: col.highlight } : undefined">
                  <td><strong>{{ col.name }}</strong></td>
                  <td><span class="tecnm-badge" :class="col.badgeClass" style="font-size: 0.7rem;">{{ col.badge }}</span></td>
                  <td>{{ col.format }}</td>
                  <td>{{ col.example }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>

        <div class="tecnm-form-group">
          <label for="companyExcelFileInput" class="tecnm-label">Archivo Excel (.xlsx, .xls) (Hasta 5MB) *</label>
          <input
            id="companyExcelFileInput"
            type="file"
            class="tecnm-form-control"
            accept=".xlsx,.xls"
            :disabled="isImporting"
            required
            @change="emit('fileChange', $event)"
          />
          <small class="tecnm-hint">Solo se permiten archivos de hasta 5MB (.xlsx o .xls).</small>
        </div>

        <div class="tecnm-modal-footer">
          <button
            type="button"
            class="tecnm-btn tecnm-btn-secondary"
            :disabled="isImporting"
            @click="emit('close')"
          >
            Cerrar
          </button>
          <button
            type="submit"
            class="tecnm-btn tecnm-btn-primary"
            :disabled="mutationPending || isImporting || !importFile"
          >
            <span v-if="!isImporting">Subir y Procesar</span>
            <span v-else class="login-spinner"></span>
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
