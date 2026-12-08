import apiClient from '@/shared/api'

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchCareers(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/careers', { params })
  return data
}

export async function createCareer(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/careers', payload)
  return data
}

export async function updateCareer(id: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.put(`/v1/careers/${id}`, payload)
  return data
}

export async function toggleCareerStatus(id: number | string) {
  const { data } = await apiClient.patch(`/v1/careers/${id}/toggle-status`)
  return data
}

export async function fetchGlobalDocumentDeadlines() {
  const { data } = await apiClient.get('/v1/students/document-deadlines/global')
  return data
}

export async function updateGlobalDocumentDeadlines(payload: Record<string, unknown>) {
  const { data } = await apiClient.put('/v1/students/document-deadlines/global', payload)
  return data
}

export async function fetchAdminStudents(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/students', { params })
  return data
}

export async function fetchAdvisorOptions() {
  const { data } = await apiClient.get('/v1/advisors/options')
  return data
}

export async function fetchAdminDashboard() {
  const { data } = await apiClient.get('/v1/admin/dashboard')
  return data
}

export async function fetchReleasableReports(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/admin/reports/releasable', { params })
  return data
}

export async function exportReleasableReports(params: Record<string, unknown>) {
  return apiClient.get('/v1/admin/reports/releasable/export', { params, responseType: 'blob' })
}

export async function generateReleaseLetter(projectId: number | string) {
  const { data } = await apiClient.post(`/v1/admin/reports/release-letter/${projectId}`)
  return data
}

export async function fetchRoles(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/roles', { params })
  return data
}

export async function fetchRoleModulesPermissions() {
  const { data } = await apiClient.get('/v1/roles/modules-permissions')
  return data
}

export async function fetchRoleById(id: number | string) {
  const { data } = await apiClient.get(`/v1/roles/${id}`)
  return data
}

export async function saveRole(id: number | string | null, payload: Record<string, unknown>) {
  if (id) {
    const { data } = await apiClient.put(`/v1/roles/${id}`, payload)
    return data
  }
  const { data } = await apiClient.post('/v1/roles', payload)
  return data
}

export async function deleteRole(id: number | string) {
  const { data } = await apiClient.delete(`/v1/roles/${id}`)
  return data
}

export async function fetchRoleUsers(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/roles/users', { params })
  return data
}

export async function saveRoleUser(id: number | string | null, payload: Record<string, unknown>) {
  if (id) {
    const { data } = await apiClient.put(`/v1/roles/users/${id}`, payload)
    return data
  }
  const { data } = await apiClient.post('/v1/roles/users', payload)
  return data
}

export async function fetchStudentFormatReviewBundle(studentId: number | string) {
  const [studentRes, docsRes, deadlinesRes] = await Promise.all([
    apiClient.get(`/v1/students/${studentId}`).catch(() => ({ data: null })),
    apiClient.get(`/v1/students/${studentId}/format-documents`).catch(() => ({ data: null })),
    apiClient.get(`/v1/students/${studentId}/document-deadlines`).catch(() => ({ data: null })),
  ])
  return {
    student: studentRes.data,
    documents: docsRes.data,
    deadlines: deadlinesRes.data,
  }
}

export async function updateFormatDocumentStatus(
  docId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.patch(`/v1/documents/${docId}/status`, payload)
  return data
}

export async function downloadFormatDocument(docId: number | string) {
  return apiClient.get(`/v1/documents/${docId}/download`, { responseType: 'blob' })
}

export async function fetchSmtpSettings() {
  const { data } = await apiClient.get('/v1/system/settings/smtp')
  return data
}

export async function updateSmtpSettings(payload: Record<string, unknown>) {
  const { data } = await apiClient.put('/v1/system/settings/smtp', payload)
  return data
}

export async function testSmtpSettings(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/system/settings/smtp/test', payload)
  return data
}

export async function fetchPresentationLetterTemplate() {
  const { data } = await apiClient.get('/v1/system/settings/template/presentation-letter')
  return data
}

export async function updatePresentationLetterTemplate(payload: Record<string, unknown>) {
  const { data } = await apiClient.put('/v1/system/settings/template/presentation-letter', payload)
  return data
}

export async function uploadPresentationLetterWord(formData: FormData) {
  const { data } = await apiClient.post(
    '/v1/system/settings/template/presentation-letter/upload-word',
    formData,
    { headers: { 'Content-Type': 'multipart/form-data' } }
  )
  return data
}

export async function uploadPresentationLetterHtml(formData: FormData) {
  const { data } = await apiClient.post(
    '/v1/system/settings/template/presentation-letter/upload',
    formData,
    { headers: { 'Content-Type': 'multipart/form-data' } }
  )
  return data
}

export async function resetPresentationLetterTemplate() {
  const { data } = await apiClient.post('/v1/system/settings/template/presentation-letter/reset')
  return data
}

export async function previewPresentationLetterTemplate(payload?: Record<string, unknown>) {
  return apiClient.post('/v1/system/settings/template/presentation-letter/preview', payload ?? {}, {
    responseType: 'blob',
  })
}

export async function fetchGeneralSystemSettings() {
  const { data } = await apiClient.get('/v1/system/settings/general')
  return data
}

export async function updateGeneralSystemSettings(payload: Record<string, unknown>) {
  const { data } = await apiClient.put('/v1/system/settings/general', payload)
  return data
}
