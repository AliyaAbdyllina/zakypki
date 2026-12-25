<script setup>
import { onMounted, ref } from 'vue'
import TicketTable from '../components/TicketTable.vue'
import { getTickets, getSpecialists, assignTicket, changeTicketStatus } from '../api/tickets.js'
import { canAssign } from '../auth/session.js'
import { items, replaceItems } from '../ticketsStore.js'

const state = ref('loading')
const errorMessage = ref('')
const specialists = ref([])
const busyId = ref(null)
const actionError = ref('')

async function loadTickets() {
  state.value = 'loading'
  errorMessage.value = ''

  try {
    const [tickets, users] = await Promise.all([getTickets(), canAssign.value ? getSpecialists() : Promise.resolve([])])
    specialists.value = users
    if (!Array.isArray(tickets)) {
      throw new Error('Сервер вернул данные списка в неверном формате.')
    }

    replaceItems(tickets)
    state.value = tickets.length === 0 ? 'empty' : 'data'
  } catch (error) {
    errorMessage.value = error?.message || 'Не удалось загрузить список заявок.'
    state.value = 'error'
  }
}

async function performAction(operation, id, value) {
  if (busyId.value !== null) return
  busyId.value = id
  actionError.value = ''
  try {
    await operation(id, value)
    replaceItems(await getTickets())
  } catch (error) {
    actionError.value = error.message || 'Не удалось выполнить действие.'
  } finally {
    busyId.value = null
  }
}

onMounted(loadTickets)
</script>

<template>
  <main class="main">
    <section>
      <h1>Список заявок</h1>
      <p class="hint">Заявки из PostgreSQL. Доступные действия определяются вашей ролью.</p>
      <p v-if="actionError" role="alert">{{ actionError }}</p>
      <p v-if="state === 'loading'" role="status">Загрузка…</p>
      <p v-else-if="state === 'empty'">Записей пока нет</p>
      <TicketTable v-else-if="state === 'data'" :items="items" :specialists="specialists" :busy-id="busyId"
        @assign="(id, value) => performAction(assignTicket, id, value)"
        @status="(id, value) => performAction(changeTicketStatus, id, value)" />
      <p v-else-if="state === 'error'" role="alert">Не удалось загрузить заявки: {{ errorMessage }}</p>
    </section>
  </main>
</template>

<style scoped>
.main {
  max-width: 1040px;
  padding: 28px 32px 48px;
  margin: 0 auto;
}

h1 {
  margin: 0 0 6px;
  font-size: 24px;
  font-weight: 600;
}

.hint {
  margin: 0 0 20px;
  font-size: 14px;
  color: #55606e;
}

@media (max-width: 600px) {
  .main {
    padding-right: 16px;
    padding-left: 16px;
  }
}
</style>
