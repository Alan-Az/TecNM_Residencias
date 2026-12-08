import apiClient from '@/shared/api'

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchPendingAcceptanceDocuments(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/documents/pending-acceptance', { params })
  return data
}

export async function fetchAdminDashboardStats(params?: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/admin/dashboard', { params })
  return data
}

export async function fetchDashboardProjects(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/projects', { params })
  return data
}

export async function fetchDashboardCompanies(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/companies', { params })
  return data
}

export async function fetchDashboardAdvisors(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/advisors', { params })
  return data
}

export async function fetchDashboardStudents(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/students', { params })
  return data
}

export async function fetchAdvisorProjects(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/projects/advisor/me', { params })
  return data
}

export async function fetchCurrentStudentMe(params?: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/students/me', { params })
  return data
}

export async function fetchMyProjects(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/projects/me', { params })
  return data
}

export async function fetchMyDocumentDeadlines(params?: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/students/me/document-deadlines', { params })
  return data
}

export async function fetchProjectDocuments(projectId: number | string, params?: Record<string, unknown>) {
  const { data } = await apiClient.get(`/v1/documents/project/${projectId}`, { params })
  return data
}

export async function fetchProjectActivities(projectId: number | string, params?: Record<string, unknown>) {
  const { data } = await apiClient.get(`/v1/projects/${projectId}/activities`, { params })
  return data
}

export async function fetchCurrentAdvisorMe() {
  const { data } = await apiClient.get('/v1/advisors/me')
  return data
}
