import apiClient from '@/shared/api'

export async function fetchOfficialTemplates(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/official-templates', { params })
  return data
}

export async function downloadOfficialTemplate(templateId: number | string) {
  return apiClient.get(`/v1/official-templates/${templateId}/download`, { responseType: 'blob' })
}

export async function downloadOfficialTemplateVersion(
  templateId: number | string,
  versionId: number | string
) {
  return apiClient.get(`/v1/official-templates/${templateId}/versions/${versionId}/download`, {
    responseType: 'blob',
  })
}

export async function updateOfficialTemplate(
  templateId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.put(`/v1/official-templates/${templateId}`, payload)
  return data
}

export async function createOfficialTemplate(formData: FormData) {
  const { data } = await apiClient.post('/v1/official-templates', formData, {
    headers: { 'Content-Type': 'multipart/form-data' },
  })
  return data
}

export async function uploadOfficialTemplateVersion(
  templateId: number | string,
  formData: FormData
) {
  const { data } = await apiClient.post(
    `/v1/official-templates/${templateId}/new-version`,
    formData,
    { headers: { 'Content-Type': 'multipart/form-data' } }
  )
  return data
}

export async function fetchOfficialTemplateHistory(templateId: number | string) {
  const { data } = await apiClient.get(`/v1/official-templates/${templateId}/history`)
  return data
}

export async function deactivateOfficialTemplate(templateId: number | string) {
  const { data } = await apiClient.delete(`/v1/official-templates/${templateId}`)
  return data
}

export async function activateOfficialTemplate(templateId: number | string) {
  const { data } = await apiClient.patch(`/v1/official-templates/${templateId}/activate`)
  return data
}
