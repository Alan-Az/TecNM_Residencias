/**
 * Cliente ligero SignalR (protocolo JSON sobre WebSocket) sin dependencias externas.
 * Se conecta a /hubs/notifications enviando el JWT en access_token y emite
 * eventos recibidos (ReceiveNotification) hacia la UI en tiempo real.
 */

const RECORD_SEPARATOR = '\x1e'

export interface NotificationHubConnection {
  stop: () => void
}

export function createNotificationHubConnection(
  getToken: () => string | null,
  onNotification: (payload: unknown) => void
): NotificationHubConnection {
  let socket: WebSocket | null = null
  let reconnectTimer: ReturnType<typeof setTimeout> | null = null
  let stopped = false

  function buildWsUrl(token: string) {
    const proto = window.location.protocol === 'https:' ? 'wss:' : 'ws:'
    return `${proto}//${window.location.host}/hubs/notifications?access_token=${encodeURIComponent(token)}`
  }

  function scheduleReconnect() {
    if (stopped || reconnectTimer) return
    reconnectTimer = setTimeout(() => {
      reconnectTimer = null
      connect()
    }, 5000)
  }

  function connect() {
    if (stopped) return
    const token = getToken()
    if (!token) return

    try {
      socket = new WebSocket(buildWsUrl(token))

      socket.onopen = () => {
        // Handshake requerido por ASP.NET Core SignalR JSON Hub Protocol
        socket?.send(JSON.stringify({ protocol: 'json', version: 1 }) + RECORD_SEPARATOR)
      }

      socket.onmessage = (event: MessageEvent) => {
        if (typeof event.data !== 'string') return
        const frames = event.data.split(RECORD_SEPARATOR).filter(Boolean)
        for (const frame of frames) {
          try {
            const msg = JSON.parse(frame) as { type?: number; target?: string; arguments?: unknown[] }
            // type 1 = Invocation, target = ReceiveNotification
            if (msg.type === 1 && msg.target === 'ReceiveNotification' && Array.isArray(msg.arguments)) {
              const payload = msg.arguments[0]
              if (payload) onNotification(payload)
            } else if (msg.type === 6 && socket?.readyState === WebSocket.OPEN) {
              // Ping -> responder Ping
              socket.send(JSON.stringify({ type: 6 }) + RECORD_SEPARATOR)
            }
          } catch {
            // Ignorar frames incompletos o de handshake vacío
          }
        }
      }

      socket.onclose = () => {
        socket = null
        scheduleReconnect()
      }

      socket.onerror = () => {
        socket?.close()
      }
    } catch {
      scheduleReconnect()
    }
  }

  function stop() {
    stopped = true
    if (reconnectTimer) {
      clearTimeout(reconnectTimer)
      reconnectTimer = null
    }
    if (socket) {
      socket.close()
      socket = null
    }
  }

  connect()
  return { stop }
}
