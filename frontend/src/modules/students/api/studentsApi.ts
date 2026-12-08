import apiClient from '@/shared/api'

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchAdvisorOptions() {
  const { data } = await apiClient.get('/v1/advisors/options')
  return data
}

export async function fetchStudents(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/students', { params })
  return data
}

export async function fetchStudentById(id: number | string) {
  const { data } = await apiClient.get(`/v1/students/${id}`)
  return data
}

export async function fetchStudentProfileByEndpoint(url: string) {
  const { data } = await apiClient.get(url)
  return data
}

export async function fetchStudentCurrentProject(studentId?: number | string | null) {
  if (studentId) {
    const { data } = await apiClient.get(`/v1/projects/student/${studentId}`)
    return data
  }
  const { data } = await apiClient.get('/v1/projects/me/current')
  return data
}

export async function fetchProjectDocuments(projectId: number | string, params?: Record<string, unknown>) {
  const { data } = await apiClient.get(`/v1/documents/project/${projectId}`, { params })
  return data
}

export async function downloadDocumentBlob(docId: number | string) {
  return apiClient.get(`/v1/documents/${docId}/download`, { responseType: 'blob' })
}

export async function createStudent(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/students', payload)
  return data
}

export async function updateStudent(id: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.put(`/v1/students/${id}`, payload)
  return data
}

export async function deactivateStudent(id: number | string) {
  const { data } = await apiClient.delete(`/v1/students/${id}`)
  return data
}

export async function activateStudent(id: number | string) {
  const { data } = await apiClient.patch(`/v1/students/${id}/activate`)
  return data
}

export async function blockStudent(id: number | string, reason: string) {
  const { data } = await apiClient.patch(`/v1/students/${id}/block`, { reason })
  return data
}

export async function unblockStudent(id: number | string) {
  const { data } = await apiClient.patch(`/v1/students/${id}/unblock`)
  return data
}

export async function sendPresentationLetter(studentId: number | string) {
  const { data } = await apiClient.post(`/v1/students/${studentId}/presentation-letter/send`)
  return data
}

export async function massSendPresentationLetters() {
  const { data } = await apiClient.post('/v1/students/presentation-letters/mass-send')
  return data
}

export async function importStudentsExcel(formData: FormData) {
  const { data } = await apiClient.post('/v1/students/import-excel', formData, {
    headers: { 'Content-Type': 'multipart/form-data' },
  })
  return data
}

export async function downloadStudentImportTemplate() {
  return apiClient.get('/v1/students/import/template', { responseType: 'blob' })
}

export async function exportStudents(params: Record<string, unknown>) {
  return apiClient.get('/v1/students/export', { params, responseType: 'blob' })
}
