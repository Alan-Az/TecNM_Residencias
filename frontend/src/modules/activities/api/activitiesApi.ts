import apiClient from '@/shared/api'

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

export async function fetchProjectActivities(projectId: number | string) {
  const { data } = await apiClient.get(`/v1/projects/${projectId}/activities`)
  return data
}

export async function saveActivityProgress(
  projectId: number | string,
  payload: Record<string, unknown>
) {
  return apiClient.post(`/v1/projects/${projectId}/activities/progress`, payload)
}

export async function validateProjectActivity(
  projectId: number | string,
  activityId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.post(
    `/v1/projects/${projectId}/activities/${activityId}/validate`,
    payload
  )
  return data
}

export async function updateProjectActivity(
  projectId: number | string,
  activityId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.put(`/v1/projects/${projectId}/activities/${activityId}`, payload)
  return data
}

export async function createProjectActivity(
  projectId: number | string,
  payload: Record<string, unknown>
) {
  const { data } = await apiClient.post(`/v1/projects/${projectId}/activities`, payload)
  return data
}
