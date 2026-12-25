import { computed, ref } from 'vue'
import { replaceItems } from '../ticketsStore.js'

const storageKey = 'zakypki.session'
function readSession() {
  try {
    return JSON.parse(sessionStorage.getItem(storageKey) || 'null')
  } catch {
    return null
  }
}
export const session = ref(readSession())
export const currentUser = computed(() => session.value?.user || null)
export const isAuthenticated = computed(() => Boolean(session.value?.accessToken && Date.parse(session.value.expiresAt) > Date.now()))
export const canCreate = computed(() => currentUser.value?.role === 'SupplyEmployee')
export const canAssign = computed(() => ['SupplyEmployee', 'SupplyManager'].includes(currentUser.value?.role))

export function setSession(value) {
  session.value = value
  sessionStorage.setItem(storageKey, JSON.stringify(value))
}
export function clearSession() {
  session.value = null
  sessionStorage.removeItem(storageKey)
  replaceItems([])
}
export function getAccessToken() {
  if (!session.value?.accessToken || Date.parse(session.value.expiresAt) <= Date.now()) {
    clearSession()
    return null
  }
  return session.value.accessToken
}
