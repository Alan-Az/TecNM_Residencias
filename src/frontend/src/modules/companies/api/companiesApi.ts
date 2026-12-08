import apiClient from '@/shared/api'

export async function fetchCompanies(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/companies', { params })
  return data
}

export async function fetchCompanyById(id: number | string) {
  const { data } = await apiClient.get(`/v1/companies/${id}`)
  return data
}

export async function fetchCompanyOptions() {
  const { data } = await apiClient.get('/v1/companies/options')
  return data
}

export async function createCompany(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/companies', payload)
  return data
}

export async function updateCompany(id: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.put(`/v1/companies/${id}`, payload)
  return data
}

export async function deactivateCompany(id: number | string) {
  const { data } = await apiClient.delete(`/v1/companies/${id}`)
  return data
}

export async function activateCompany(id: number | string) {
  const { data } = await apiClient.patch(`/v1/companies/${id}/activate`)
  return data
}

export async function importCompaniesExcel(formData: FormData) {
  const { data } = await apiClient.post('/v1/companies/import-excel', formData, {
    headers: { 'Content-Type': 'multipart/form-data' },
  })
  return data
}

export async function exportCompanies(params: Record<string, unknown>) {
  return apiClient.get('/v1/companies/export', { params, responseType: 'blob' })
}

export async function downloadCompanyImportTemplate() {
  return apiClient.get('/v1/companies/import/template', { responseType: 'blob' })
}

export async function fetchCompanyAgreements(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/companies/agreements', { params })
  return data
}

export async function createCompanyAgreement(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/companies/agreements', payload)
  return data
}

export async function updateCompanyAgreement(id: number | string, payload: Record<string, unknown>) {
  const { data } = await apiClient.put(`/v1/companies/agreements/${id}`, payload)
  return data
}

export async function deleteCompanyAgreement(id: number | string) {
  const { data } = await apiClient.delete(`/v1/companies/agreements/${id}`)
  return data
}
