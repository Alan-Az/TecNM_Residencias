import apiClient from '@/shared/api'

export async function fetchMyDocumentDeadlines() {
  const { data } = await apiClient.get('/v1/students/me/document-deadlines')
  return data
}

export async function fetchMissingChecklist(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/documents/project/${projectId}/missing-checklist`)
  return data
}

export async function fetchAdvisorById(advisorId: number | string) {
  const { data } = await apiClient.get(`/v1/advisors/${advisorId}`)
  return data
}

export async function assignAdvisorToProject(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/advisors/assign', payload)
  return data
}

export async function fetchProjectById(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/projects/${projectId}`)
  return data
}

export async function fetchCurrentStudentProject() {
  const { data } = await apiClient.get('/v1/projects/me/current')
  return data
}

export async function fetchProjectsByEndpoint(endpoint: string) {
  const { data } = await apiClient.get(endpoint)
  return data
}

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchAdvisorOptions() {
  const { data } = await apiClient.get('/v1/advisors/options')
  return data
}

export async function fetchDocumentsMatrix(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/documents/matrix', { params })
  return data
}

export async function exportDocumentsMatrix(params: Record<string, unknown>) {
  return apiClient.get('/v1/documents/matrix/export', { params, responseType: 'blob' })
}

export async function fetchProjectDocuments(projectId: number | string, params?: Record<string, unknown>) {
  const { data } = await apiClient.get(`/v1/documents/project/${projectId}`, { params })
  return data
}

export async function uploadDocument(formData: FormData) {
  const { data } = await apiClient.post('/v1/documents', formData)
  return data
}

export async function downloadDocumentBlob(docId: number | string) {
  return apiClient.get(`/v1/documents/${docId}/download`, { responseType: 'blob' })
}

export async function fetchProjectAdvisorySessions(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/evaluations/advisory-sessions/project/${projectId}`)
  return data
}

export async function updateDocumentStatus(docId: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.patch(`/v1/documents/${docId}/status`, payload)
  return data
}

export async function deleteDocument(docId: number | string) {
  const { data } = await apiClient.delete(`/v1/documents/${docId}`)
  return data
}
