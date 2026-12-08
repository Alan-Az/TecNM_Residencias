import apiClient from '@/shared/api'

export async function fetchPendingNotifications() {
  const { data } = await apiClient.get('/v1/notifications/pending')
  return data
}

export async function markNotificationAsRead(id: number | string) {
  const { data } = await apiClient.patch(`/v1/notifications/${id}/read`)
  return data
}

export async function fetchNotificationUserOptions(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/notifications/user-options', { params })
  return data
}

export async function fetchAllCareers() {
  const { data } = await apiClient.get('/v1/careers/all')
  return data
}

export async function fetchNotificationsHistory(params: Record<string, unknown>) {
  const { data } = await apiClient.get('/v1/notifications/history', { params })
  return data
}

export async function broadcastNotification(payload: Record<string, unknown>) {
  const { data } = await apiClient.post('/v1/notifications', payload)
  return data
}

export async function deleteNotification(id: number | string) {
  const { data } = await apiClient.delete(`/v1/notifications/${id}`)
  return data
}
