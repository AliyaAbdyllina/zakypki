import { createRouter, createWebHistory } from 'vue-router'
import TicketList from './pages/TicketList.vue'
import TicketNew from './pages/TicketNew.vue'
import Login from './pages/Login.vue'
import { canCreate, getAccessToken } from './auth/session.js'

const routes = [
  { path: '/', component: TicketList },
  { path: '/new', component: TicketNew, meta: { create: true } },
  { path: '/login', component: Login },
]

const router = createRouter({
  history: createWebHistory(),
  routes,
})

router.beforeEach((to) => {
  if (to.path !== '/login' && !getAccessToken()) return { path: '/login', query: { redirect: to.fullPath } }
  if (to.meta.create && !canCreate.value) return '/'
})
window.addEventListener('auth-required', () => {
  if (router.currentRoute.value.path !== '/login')
    router.replace({ path: '/login', query: { redirect: router.currentRoute.value.fullPath } })
})

export default router
