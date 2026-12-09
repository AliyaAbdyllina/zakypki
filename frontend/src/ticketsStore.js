import { ref } from 'vue'

// Демонстрационные записи ЛР3: настоящих данных пока нет.
export const items = ref([
  {
    id: 1,
    number: 'ЗК-101',
    title: 'Закупка алюминиевого листа',
    materialId: 2,
    description: 'Лист для партии кастрюль на следующий месяц',
    assigneeUserId: null,
    status: 'New',
  },
  {
    id: 2,
    number: 'ЗК-102',
    title: 'Закупка стального листа',
    materialId: 1,
    description: 'Лист для производства крышек',
    assigneeUserId: 5,
    status: 'InProgress',
  },
])

export function addItem({ title, materialId, description }) {
  const lastSequence = items.value.reduce((max, item) => {
    const temporaryNumber = /^TMP-(\d+)$/.exec(item.number)
    const numberSequence = temporaryNumber ? Number(temporaryNumber[1]) : 0
    const idSequence = Number.isInteger(item.id) ? item.id : 0

    return Math.max(max, idSequence, numberSequence)
  }, 0)
  const id = lastSequence + 1

  const item = {
    id,
    number: `TMP-${id}`,
    title,
    materialId,
    description,
    assigneeUserId: null,
    status: 'New',
  }

  items.value.push(item)
  return item
}
