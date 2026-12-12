import { mockCreateTicket, mockGetTickets } from './mockTickets.js'

const USE_MOCK = true
const API_PATH = '/api/purchase-requests'

export class ApiError extends Error {
  constructor(status, data) {
    super(data?.message || `Запрос завершился с кодом ${status}.`)
    this.name = 'ApiError'
    this.status = status
    this.data = data
    this.kind = 'http'
  }
}

async function readResponse(response) {
  const text = await response.text()
  if (!text) return null
  try {
    return JSON.parse(text)
  } catch {
    return { message: text }
  }
}

function unwrapMockResult(result) {
  if (!result.ok) throw new ApiError(result.status, result.data)
  return result.data
}

function apiUrl() {
  const baseUrl = import.meta.env.VITE_API_BASE_URL || ''
  return `${baseUrl.replace(/\/$/, '')}${API_PATH}`
}

export async function getTickets() {
  if (USE_MOCK) return unwrapMockResult(await mockGetTickets())

  const response = await fetch(apiUrl())
  const data = await readResponse(response)
  if (!response.ok) throw new ApiError(response.status, data)
  return data
}

export async function createTicket(body) {
  const requestBody = {
    title: body.title,
    materialId: body.materialId,
    description: body.description,
  }

  if (USE_MOCK) return unwrapMockResult(await mockCreateTicket(requestBody))

  const response = await fetch(apiUrl(), {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(requestBody),
  })
  const data = await readResponse(response)
  if (!response.ok) throw new ApiError(response.status, data)
  return data
}
