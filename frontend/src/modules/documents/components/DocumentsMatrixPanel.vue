<script setup lang="ts">
import { UiTable } from '@/shared/components'
import TecnmTableToolbar from '@/shared/components/TecnmTableToolbar.vue'
import TecnmAdvisorFilter from '@/shared/components/TecnmAdvisorFilter.vue'
import TecnmExportButton from '@/shared/components/TecnmExportButton.vue'
import TecnmPagination from '@/shared/components/TecnmPagination.vue'

defineProps<{
  matrixItems: any[]
  matrixLoading: boolean
  matrixPage: number
  matrixPageSize: number
  matrixTotalCount: number
  matrixTotalPages: number
  careersList: any[]
  advisorOptions: any[]
  isExportingMatrix: boolean
  isCareerHead: boolean
  isAdvisorRole: boolean
}>()

const matrixSearch = defineModel<string>('matrixSearch', { default: '' })
const matrixCareerFilter = defineModel<string>('matrixCareerFilter', { default: '' })
const matrixCompletionFilter = defineModel<string>('matrixCompletionFilter', { default: '' })
const matrixAdvisorFilter = defineModel<string>('matrixAdvisorFilter', { default: '' })

const emit = defineEmits<{
  search: []
  export: []
  'open-detail': [item: any]
  'page-change': [page: number]
  'load-matrix': []
}>()
</script>

<template>
  <div class="tecnm-card">
    <div class="tecnm-card-header">
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" class="tecnm-header-icon" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor">
          <path stroke-linecap="round" stroke-linejoin="round" d="M3.75 9.776c.112-.017.227-.026.344-.026h15.812c.117 0 .232.009.344.026m-16.5 0a2.25 2.25 0 0 0-1.883 2.542l.857 6a2.25 2.25 0 0 0 2.227 1.932H19.05a2.25 2.25 0 0 0 2.227-1.932l.857-6a2.25 2.25 0 0 0-1.883-2.542m-16.5 0V6A2.25 2.25 0 0 1 6 3.75h3.879a1.5 1.5 0 0 1 1.06.44l2.122 2.12a1.5 1.5 0 0 0 1.06.44H18A2.25 2.25 0 0 1 20.25 9v.776" />
        </svg>
        <h3 class="tecnm-card-title">Matriz de Expedientes Digitales por Residente</h3>
      </div>
      <div class="tecnm-d-flex tecnm-align-center tecnm-gap-2">
        <span class="tecnm-badge tecnm-badge-neutral">{{ matrixTotalCount }} Residentes Registrados</span>
      </div>
    </div>

    <TecnmTableToolbar
      v-model="matrixSearch"
      search-placeholder="Buscar por estudiante, no. de control o anteproyecto..."
      @search="emit('search')"
    >
      <template #filters>
        <select
          v-if="!isCareerHead"
          v-model="matrixCareerFilter"
          class="tecnm-form-control tecnm-filter-select"
          style="width: auto; min-width: 180px;"
          @change="emit('search')"
        >
          <option value="">Todas las Carreras</option>
          <option v-for="c in careersList" :key="c.id" :value="String(c.id)">
            {{ c.name }}
          </option>
        </select>

        <select
          v-model="matrixCompletionFilter"
          class="tecnm-form-control tecnm-filter-select"
          style="width: auto; min-width: 190px;"
          @change="emit('search')"
        >
          <option value="">Todos los Estados</option>
          <option value="completed">Completados (100% de archivos)</option>
          <option value="incomplete">Incompletos (Archivos faltantes)</option>
        </select>

        <TecnmAdvisorFilter
          v-if="!isAdvisorRole"
          v-model="matrixAdvisorFilter"
          :advisors="advisorOptions"
          :show-label="false"
          placeholder="Buscar asesor..."
          empty-value=""
          @change="emit('search')"
        />
      </template>

      <template #actions>
        <TecnmExportButton
          id="exportMatrixExcelBtn"
          formats="excel"
          :loading="isExportingMatrix || matrixLoading"
          label="Descargar Excel"
          @export="emit('export')"
        />
      </template>
    </TecnmTableToolbar>

    <div class="tecnm-card-body tecnm-p-0">
      <UiTable label="Documentos del expediente" class="tecnm-table-responsive">
        <table class="tecnm-table tecnm-table-striped">
          <thead>
            <tr>
              <th>Estudiante</th>
              <th>Carrera</th>
              <th>Asesor Asignado</th>
              <th title="Solicitud de Residencia">Solicitud</th>
              <th title="Carta de Aceptación">C. Aceptación</th>
              <th title="Dictamen de Aprobación">Dictamen</th>
              <th title="Oficio de Liberación">Liberación</th>
              <th>Estatus Expediente</th>
              <th style="text-align: right;">Acciones</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="matrixLoading">
              <td colspan="9" class="tecnm-table-empty">Cargando matriz de expedientes...</td>
            </tr>
            <tr v-else-if="matrixItems.length === 0">
              <td colspan="9" class="tecnm-table-empty">No se encontraron expedientes con los criterios seleccionados.</td>
            </tr>
            <tr v-for="item in matrixItems" v-else :key="item.projectId">
              <td>
                <strong>{{ item.studentName }}</strong>
                <div class="tecnm-text-sub">Ctrl: {{ item.studentControlNumber }}</div>
              </td>
              <td><span>{{ item.careerName }}</span></td>
              <td>
                <span v-if="item.advisorName" style="font-weight: 500;">{{ item.advisorName }}</span>
                <span v-else class="tecnm-badge tecnm-badge-secondary" style="font-size: 0.75rem;">Sin Asignar</span>
              </td>
              <td>
                <span v-if="item.documents['solicitud'] || (item.projectStatus !== 'cancelled' && item.projectStatus !== 'draft')" class="tecnm-badge tecnm-badge-success" title="Solicitud iniciada y confirmada">Registrada</span>
                <span v-else class="tecnm-badge tecnm-badge-warning" style="font-weight: 600;" title="Sin entregar">Faltante</span>
              </td>
              <td>
                <span v-if="item.documents['carta_aceptacion'] || (item.isAccreditation && item.documents['constancia_acreditacion'])" class="tecnm-badge tecnm-badge-success" :title="item.isAccreditation ? 'Acreditado vía InnovaTecNM' : 'Subido'">
                  {{ item.isAccreditation ? 'Acreditado' : 'Subido' }}
                </span>
                <span v-else class="tecnm-badge tecnm-badge-warning" style="font-weight: 600;" title="Sin entregar">Faltante</span>
              </td>
              <td>
                <span v-if="item.documents['dictamen']" class="tecnm-badge tecnm-badge-success" title="Subido">Subido</span>
                <span v-else class="tecnm-badge tecnm-badge-warning" style="font-weight: 600;" title="Sin entregar">Faltante</span>
              </td>
              <td>
                <span v-if="item.documents['libranza']" class="tecnm-badge tecnm-badge-success" title="Subido">Subido</span>
                <span v-else class="tecnm-badge tecnm-badge-warning" style="font-weight: 600;" title="Sin entregar">Faltante</span>
              </td>
              <td>
                <span v-if="item.isCompleted" class="tecnm-badge tecnm-badge-success" style="font-weight: 700;">✓ Completado</span>
                <span v-else class="tecnm-badge tecnm-badge-warning">Incompleto ({{ item.uploadedCount }}/{{ item.requiredCount }})</span>
              </td>
              <td style="text-align: right;">
                <button
                  type="button"
                  class="tecnm-btn tecnm-btn-secondary tecnm-btn-sm"
                  @click="emit('open-detail', item)"
                >
                  Ver Archivos &rarr;
                </button>
              </td>
            </tr>
          </tbody>
        </table>
      </UiTable>
    </div>

    <div class="tecnm-card-footer">
      <TecnmPagination
        :current-page="matrixPage"
        :total-pages="matrixTotalPages"
        :total-count="matrixTotalCount"
        :page-size="matrixPageSize"
        @update:current-page="(p: number) => emit('page-change', p)"
        @page-change="emit('load-matrix')"
      />
    </div>
  </div>
</template>
