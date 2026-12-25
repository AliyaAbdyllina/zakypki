import { request } from './request.js'
export { ApiError } from './request.js'

const path = '/api/purchase-requests'
export const getTickets = () => request(path)
export const getTicket = (id) => request(`${path}/${id}`)
export const createTicket = ({ title, materialId, description }) => request(path, {
  method: 'POST', body: { title, materialId, description },
})
export const assignTicket = (id, assigneeUserId) => request(`${path}/${id}/assignee`, {
  method: 'PATCH', body: { assigneeUserId },
})
export const changeTicketStatus = (id, status) => request(`${path}/${id}/status`, {
  method: 'PATCH', body: { status },
})
export const getMaterials = () => request('/api/materials')
export const getSpecialists = () => request('/api/users?role=PurchasingSpecialist')
