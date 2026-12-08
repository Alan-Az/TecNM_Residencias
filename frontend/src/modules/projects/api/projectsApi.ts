import apiClient from '@/shared/api'

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchAdvisorOptions() {
  const { data } = await apiClient.get('/v1/advisors/options')
  return data
}

export async function fetchCurrentStudentMe() {
  const { data } = await apiClient.get('/v1/students/me')
  return data
}

export async function fetchProjects(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/projects', { params })
  return data
}

export async function fetchProjectById(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/projects/${projectId}`)
  return data
}

export async function fetchAdvisorById(advisorId: number | string) {
  const { data } = await apiClient.get(`/v1/advisors/${advisorId}`)
  return data
}

export async function fetchProjectDocuments(projectId: number | string, params?: Record<string, unknown>) {
  const { data } = await apiClient.get(`/v1/documents/project/${projectId}`, { params })
  return data
}

export async function downloadDocumentBlob(docId: number | string) {
  return apiClient.get(`/v1/documents/${docId}/download`, { responseType: 'blob' })
}

export async function viewDocumentBlob(docId: number | string) {
  return apiClient.get(`/v1/documents/${docId}/view`, { responseType: 'blob' })
}

export async function createProject(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/projects', payload)
  return data
}

export async function updateProject(projectId: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.put(`/v1/projects/${projectId}`, payload)
  return data
}

export async function submitProject(projectId: number | string) {
  const { data } = await apiClient.patch(`/v1/projects/${projectId}/submit`)
  return data
}

export async function cancelProject(projectId: number | string) {
  const { data } = await apiClient.patch(`/v1/projects/${projectId}/cancel`)
  return data
}

export async function activateProject(projectId: number | string) {
  const { data } = await apiClient.patch(`/v1/projects/${projectId}/activate`)
  return data
}

export async function updateProjectStatus(
  projectId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.patch(`/v1/projects/${projectId}/status`, payload)
  return data
}

export async function deleteProject(projectId: number | string) {
  const { data } = await apiClient.delete(`/v1/projects/${projectId}`)
  return data
}

export async function downloadProjectPdf(projectId: number | string) {
  return apiClient.get(`/v1/projects/${projectId}/pdf`, { responseType: 'blob' })
}

export async function exportProjects(params: Record<string, unknown>) {
  return apiClient.get('/v1/projects/export', { params, responseType: 'blob' })
}

export async function assignAdvisorToProject(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/advisors/assign', payload)
  return data
}

export async function validateProjectAccreditation(
  projectId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.post(`/v1/projects/${projectId}/accreditation/validate`, payload)
  return data
}

export async function submitAccreditation(formData: FormData) {
  const { data } = await apiClient.post('/v1/projects/accreditation', formData)
  return data
}

export async function resubmitAccreditation(projectId: number | string, formData: FormData) {
  const { data } = await apiClient.post(`/v1/projects/${projectId}/accreditation/resubmit`, formData)
  return data
}
