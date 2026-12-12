import { ref } from 'vue'

// Клиентский кэш списка. Демонстрационные записи поставляет API/mock.
export const items = ref([])

export function replaceItems(nextItems) {
  items.value = nextItems
}
