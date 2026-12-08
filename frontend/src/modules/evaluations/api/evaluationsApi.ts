import apiClient from '@/shared/api'

export async function fetchTimelineHealth(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/evaluations/timeline/health', { params })
  return data
}

export async function updateSessionSupervisionNote(
  sessionId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.patch(`/v1/evaluations/sessions/${sessionId}/supervision-note`, payload)
  return data
}

export async function exportTimeline(params: Record<string, unknown>) {
  return apiClient.get('/v1/evaluations/timeline/export', { params, responseType: 'blob' })
}

export async function fetchCurrentStudentProject() {
  const { data } = await apiClient.get('/v1/projects/me/current')
  return data
}

export async function fetchProjectsByEndpoint(endpoint: string) {
  const { data } = await apiClient.get(endpoint)
  return data
}

export async function fetchCareerProjects(careerId: number | string) {
  const { data } = await apiClient.get(`/v1/projects?pageSize=50&careerId=${careerId}`)
  return data
}

export async function fetchProjectById(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/projects/${projectId}`)
  return data
}

export async function fetchProjectDocuments(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/documents/project/${projectId}`)
  return data
}

export async function fetchDocuments(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/documents', { params })
  return data
}

export async function downloadDocumentBlob(docId: number | string) {
  return apiClient.get(`/v1/documents/${docId}/download`, { responseType: 'blob' })
}

export async function fetchProjectAdvisorySessions(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/evaluations/advisory-sessions/project/${projectId}`)
  return data
}

export async function fetchProjectSessionsPaginated(
  projectId: number | string,
  params: Record<string, unknown>
) {
  const { data } = await apiClient.get(`/v1/evaluations/sessions/project/${projectId}`, { params })
  return data
}

export async function createAdvisorySession(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/evaluations/sessions', payload)
  return data
}

export async function updateAdvisorySession(
  sessionId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.put(`/v1/evaluations/sessions/${sessionId}`, payload)
  return data
}

export async function deleteAdvisorySession(sessionId: number | string) {
  const { data } = await apiClient.delete(`/v1/evaluations/sessions/${sessionId}`)
  return data
}

export async function fetchProjectEvaluations(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/evaluations/project/${projectId}`)
  return data
}

export async function createEvaluation(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/evaluations', payload)
  return data
}

export async function deleteEvaluation(evaluationId: number | string) {
  const { data } = await apiClient.delete(`/v1/evaluations/${evaluationId}`)
  return data
}
