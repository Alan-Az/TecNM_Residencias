import apiClient from '@/shared/api'

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchAdvisorOptions() {
  const { data } = await apiClient.get('/v1/advisors/options')
  return data
}

export async function fetchAdvisors(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/advisors', { params })
  return data
}

export async function fetchAdvisorById(id: number | string) {
  const { data } = await apiClient.get(`/v1/advisors/${id}`)
  return data
}

export async function createAdvisor(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/advisors', payload)
  return data
}

export async function updateAdvisor(id: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.put(`/v1/advisors/${id}`, payload)
  return data
}

export async function deactivateAdvisor(id: number | string) {
  const { data } = await apiClient.delete(`/v1/advisors/${id}`)
  return data
}

export async function activateAdvisor(id: number | string) {
  const { data } = await apiClient.patch(`/v1/advisors/${id}/activate`)
  return data
}

export async function downloadAdvisorImportTemplate() {
  return apiClient.get('/v1/advisors/import/template', { responseType: 'blob' })
}

export async function importAdvisorsExcel(formData: FormData) {
  const { data } = await apiClient.post('/v1/advisors/import/excel', formData, {
    headers: { 'Content-Type': 'multipart/form-data' },
  })
  return data
}

export async function exportAdvisors(params: Record<string, unknown>) {
  return apiClient.get('/v1/advisors/export', { params, responseType: 'blob' })
}

export async function fetchAdvisorResidents(advisorId: number | string) {
  const { data } = await apiClient.get(`/v1/advisors/${advisorId}/residents`)
  return data
}

export async function fetchStudentsForAssignment(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/students', { params })
  return data
}

export async function assignStudentAdvisor(studentId: number | string, advisorId: number) {
  const { data } = await apiClient.put(`/v1/students/${studentId}/advisor`, { advisorId })
  return data
}

export async function unassignStudentAdvisor(studentId: number | string) {
  const { data } = await apiClient.delete(`/v1/students/${studentId}/advisor`)
  return data
}

export async function batchAssignStudentAdvisor(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/students/batch-assign-advisor', payload)
  return data
}
