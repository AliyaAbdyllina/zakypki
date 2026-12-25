import { request } from './request.js'

export const login = (login, password) => request('/api/auth/login', {
  method: 'POST', authenticated: false, body: { login, password },
})
