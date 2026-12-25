import { ref } from 'vue'

// Клиентский кэш списка. Источник данных — защищённый API PostgreSQL.
export const items = ref([])

export function replaceItems(nextItems) {
  items.value = nextItems
}
