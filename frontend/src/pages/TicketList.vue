<script setup>
import { onMounted, ref } from 'vue'
import TicketTable from '../components/TicketTable.vue'
import { getTickets } from '../api/tickets.js'
import { items, replaceItems } from '../ticketsStore.js'

const state = ref('loading')
const errorMessage = ref('')

async function loadTickets() {
  state.value = 'loading'
  errorMessage.value = ''

  try {
    const tickets = await getTickets()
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

onMounted(loadTickets)
</script>

<template>
  <main class="main">
    <section>
      <h1>Список заявок</h1>
      <p class="hint">Демонстрационные записи. Названия материалов и исполнителей появятся позже, пока показаны их номера.</p>
      <p v-if="state === 'loading'" role="status">Загрузка…</p>
      <p v-else-if="state === 'empty'">Записей пока нет</p>
      <TicketTable v-else-if="state === 'data'" :items="items" />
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
