import apiClient from '@/shared/api'

export interface StudentProfileSummary {
  firstName?: string
  lastName?: string
  lastName2?: string
  controlNumber?: string
  careerId?: number
}

export interface AdvisorProfileSummary {
  id?: number
  fullName?: string
}

export interface CentralLoginResponse<TUser = unknown> {
  token: string
  user: TUser
}

export async function fetchCurrentStudentProfile() {
  const { data } = await apiClient.get<StudentProfileSummary>('/v1/students/me')
  return data
}

export async function fetchCurrentAdvisorProfile() {
  const { data } = await apiClient.get<AdvisorProfileSummary>('/v1/advisors/me')
  return data
}

export async function postCentralLoginComplete<TUser = unknown>() {
  const { data } = await apiClient.post<CentralLoginResponse<TUser>>('/v1/auth/central/complete')
  return data
}
