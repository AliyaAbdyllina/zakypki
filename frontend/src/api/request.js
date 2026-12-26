import { clearSession, getAccessToken } from '../auth/session.js'

const useMock = import.meta.env.VITE_USE_MOCK === 'true'
const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000').replace(/\/$/, '')

export class ApiError extends Error {
  constructor(status, data) {
    const fields = Object.values(data?.errors || {}).flat().join(' ')
    super(fields || data?.detail || data?.message || data?.title || `Ошибка запроса: ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.data = data
    this.kind = 'http'
  }
}

export async function request(path, { method = 'GET', body, authenticated = true } = {}) {
  if (useMock) throw new Error('Для сквозного режима установите VITE_USE_MOCK=false и перезапустите Vite.')
  const headers = {}
  if (authenticated) {
    const token = getAccessToken()
    if (token) headers.Authorization = `Bearer ${token}`
  }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  const options = { method, headers }
  if (body !== undefined) options.body = JSON.stringify(body)
  const response = await fetch(`${apiBaseUrl}${path}`, options)
  const text = await response.text()
  let data
  try { data = text ? JSON.parse(text) : null } catch { data = { message: 'Сервер вернул неверный формат ответа.' } }
  if (response.status === 401 && authenticated) {
    clearSession()
    window.dispatchEvent(new Event('auth-required'))
  }
  if (!response.ok) throw new ApiError(response.status, data)
  return data
}
