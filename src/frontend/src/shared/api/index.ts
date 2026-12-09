import axios, { type AxiosError } from 'axios'

export const apiClient = axios.create({
  baseURL: '/api',
  headers: {
    'Content-Type': 'application/json',
  },
})

// Interceptor de Request: inyecta el token Bearer en cada petición
apiClient.interceptors.request.use(
  (config) => {
    const token = sessionStorage.getItem('authToken')
    if (token) {
      config.headers.set('Authorization', `Bearer ${token}`)
    } else {
      config.headers.delete('Authorization')
    }
    if (config.data instanceof FormData) {
      config.headers.delete('Content-Type')
    }
    return config
  },
  (error) => Promise.reject(error)
)

// Interceptor de Response: captura 401 Unauthorized y redirige a login
apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const url = error.config?.url || ''
    const isAuthRequest = url.includes('/auth/login') || url.includes('auth/login') || url.includes('/auth/central/complete')
    if (error.response?.status === 401 && !isAuthRequest && sessionStorage.getItem('authToken')) {
      sessionStorage.removeItem('authToken')
      sessionStorage.removeItem('authUser')
      if (window.location.pathname !== '/auth/login') {
        window.location.href = '/auth/login?central=1&reason=session-expired'
      }
    }
    return Promise.reject(error)
  }
)

export default apiClient

/**
 * Procesa errores de subida de archivo para dar una razón clara, minimalista
 * y sin revelar rutas, trazas ni datos sensibles del servidor.
 */
export function getUploadErrorMessage(err: AxiosError<{ message?: unknown; title?: unknown }> | null | undefined, defaultAction = 'subir el archivo') {
  if (!err) return `No se pudo ${defaultAction}: error desconocido.`
  const status = err.response?.status
  if (status === 413) {
    return `No se pudo ${defaultAction}: el archivo supera el límite máximo permitido de 5MB.`
  }
  if (status === 415) {
    return `No se pudo ${defaultAction}: formato de archivo no permitido (solo PDF, JPG o PNG).`
  }
  if (status === 403) {
    return `No se pudo ${defaultAction}: no cuenta con permisos para adjuntar este documento.`
  }
  if (status === 404) {
    return `No se pudo ${defaultAction}: el registro o expediente no fue encontrado.`
  }
  if (status === 400 || status === 409 || status === 422) {
    const raw = err.response?.data?.message || err.response?.data?.title
    if (raw && typeof raw === 'string') {
      const clean = raw.trim()
      const hasSensitive =
        clean.includes('/') ||
        clean.includes('\\') ||
        clean.includes('Exception') ||
        clean.includes('at ') ||
        clean.includes('SELECT') ||
        clean.includes('INSERT') ||
        clean.includes('Stack') ||
        clean.length > 150
      if (!hasSensitive) {
        return `No se pudo ${defaultAction}: ${clean}`
      }
    }
    return `No se pudo ${defaultAction}: los datos o el formato del archivo no son válidos.`
  }
  if (status !== undefined && status >= 500) {
    return `No se pudo ${defaultAction}: servicio temporalmente no disponible. Intente más tarde.`
  }
  if (!err.response && (err.code === 'ECONNABORTED' || err.message?.toLowerCase().includes('network'))) {
    return `No se pudo ${defaultAction}: problema de conexión con el servidor.`
  }
  return `No se pudo ${defaultAction}. Intente nuevamente.`
}

export interface AccessErrorPresentation {
  code: string
  badge: string
  tone: 'info' | 'warning' | 'danger'
  title: string
  description: string
  items: string[]
  hint: string
}

function isSensitiveRawMessage(text: string): boolean {
  return (
    text.includes('/') ||
    text.includes('\\') ||
    text.includes('Exception') ||
    text.includes('Stack') ||
    text.includes('SELECT ') ||
    text.includes('INSERT ') ||
    text.includes('UPDATE ') ||
    text.includes('DELETE ') ||
    text.includes('{') ||
    text.includes('at ') ||
    text.length > 220
  )
}

export function getFriendlyErrorMessage(err: unknown, fallback = 'Ocurrió un inconveniente temporal. Intenta nuevamente.'): string {
  if (!err || typeof err !== 'object') return fallback
  const axiosErr = err as AxiosError<{ message?: unknown; title?: unknown }>
  const status = axiosErr.response?.status
  if (status !== undefined && status >= 500) {
    return 'El servicio no está disponible temporalmente. Intenta más tarde.'
  }
  const raw = axiosErr.response?.data?.message || axiosErr.response?.data?.title
  if (typeof raw === 'string') {
    const clean = raw.trim()
    if (clean.length > 0 && !isSensitiveRawMessage(clean)) {
      return clean
    }
  }
  return fallback
}

export function parseAccessError(err: unknown, reason?: string): AccessErrorPresentation {
  const axiosErr = (err && typeof err === 'object' ? err : null) as AxiosError<{ message?: unknown; title?: unknown }> | null
  const status = axiosErr?.response?.status
  const rawMessage = typeof axiosErr?.response?.data?.message === 'string' ? axiosErr.response.data.message.trim() : ''

  if (rawMessage.startsWith('Requisitos pendientes:')) {
    const listText = rawMessage.slice('Requisitos pendientes:'.length).trim()
    const items = listText
      .split(',')
      .map((item) => item.trim())
      .filter((item) => item.length > 0 && !isSensitiveRawMessage(item))

    return {
      code: '403',
      badge: 'Requisitos pendientes',
      tone: 'warning',
      title: 'No cumples con los requisitos para Residencias',
      description: 'Para ingresar al módulo de Residencias Profesionales debes contar con los siguientes requisitos acreditados:',
      items: items.length > 0 ? items : ['Validación académica pendiente'],
      hint: 'Acude a Control Escolar o a tu Coordinación de Carrera para regularizar estos requisitos antes de volver a intentar.',
    }
  }

  if (status !== undefined && status >= 500) {
    return {
      code: String(status),
      badge: 'Servicio no disponible',
      tone: 'danger',
      title: 'No fue posible validar tu acceso',
      description: 'El servicio de autenticación institucional no respondió a tiempo. Intenta nuevamente en unos momentos.',
      items: [],
      hint: 'Regresa al portal institucional e inicia sesión nuevamente.',
    }
  }

  if (status === 401 || reason === 'session-expired' || rawMessage.toLowerCase().includes('sesión central venció')) {
    return {
      code: '401',
      badge: 'Sesión expirada',
      tone: 'warning',
      title: 'Tu sesión institucional ha expirado',
      description: 'Por seguridad, tu sesión se cerró automáticamente o el enlace de acceso ya fue utilizado.',
      items: [],
      hint: 'Regresa al portal institucional y vuelve a abrir el módulo de Residencias.',
    }
  }

  const safeDescription =
    rawMessage && !isSensitiveRawMessage(rawMessage)
      ? rawMessage
      : 'Tu cuenta no cuenta con autorización vigente para acceder al módulo de Residencias Profesionales.'

  return {
    code: String(status || 403),
    badge: 'Acceso restringido',
    tone: 'danger',
    title: 'Acceso no autorizado',
    description: safeDescription,
    items: [],
    hint: 'Si consideras que debes tener acceso, comunícate con tu Coordinación de Carrera o Administración.',
  }
}
