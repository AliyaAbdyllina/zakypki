<script setup>
import { ref } from 'vue'
import { canAssign, currentUser } from '../auth/session.js'
defineProps({
  items: { type: Array, required: true },
  specialists: { type: Array, default: () => [] },
  busyId: { type: Number, default: null },
})
const emit = defineEmits(['assign', 'status'])
const selections = ref({})
function canChange(item) {
  return currentUser.value?.role === 'PurchasingSpecialist' && item.assigneeUserId === currentUser.value.id
}

// Подписи статусов из ЛР1. В данных хранится только код.
const statusLabels = {
  New: 'Новая',
  InProgress: 'В работе',
  Closed: 'Закупка завершена',
  Cancelled: 'Отменена',
}
</script>

<template>
  <div class="table-wrap">
    <table>
      <thead>
        <tr>
          <th scope="col">Номер</th>
          <th scope="col">Заголовок</th>
          <th scope="col">Описание</th>
          <th scope="col">Материал</th>
          <th scope="col">Исполнитель</th>
          <th scope="col">Статус</th>
          <th scope="col">Действия</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="item in items" :key="item.id" :data-request-id="item.id">
          <td class="nowrap">{{ item.number }}<small class="record-id">ID: {{ item.id }}</small></td>
          <td>{{ item.title }}</td>
          <td class="description">{{ item.description }}</td>
          <td>{{ item.materialName }}</td>
          <td>{{ item.assigneeFullName || 'Не назначен' }}</td>
          <td class="nowrap">
            <span class="status" :class="`status-${item.status}`">
              {{ statusLabels[item.status] }} ({{ item.status }})
            </span>
          </td>
          <td>
            <template v-if="canAssign && item.status === 'New'">
              <select :aria-label="`Исполнитель ${item.number}`" :value="selections[item.id] ?? item.assigneeUserId ?? ''"
                :disabled="busyId !== null" @change="selections[item.id] = Number($event.target.value)">
                <option disabled value="">Выберите исполнителя</option>
                <option v-for="user in specialists" :key="user.id" :value="user.id">{{ user.fullName }}</option>
              </select>
              <button type="button" :disabled="busyId !== null || !(selections[item.id] || item.assigneeUserId)"
                @click="emit('assign', item.id, selections[item.id] || item.assigneeUserId)">Назначить</button>
            </template>
            <template v-if="canChange(item)">
              <button v-if="item.status === 'New'" type="button" :disabled="busyId !== null" @click="emit('status', item.id, 'InProgress')">В работу</button>
              <button v-if="item.status === 'InProgress'" type="button" :disabled="busyId !== null" @click="emit('status', item.id, 'Closed')">Завершить</button>
              <button v-if="['New', 'InProgress'].includes(item.status)" type="button" :disabled="busyId !== null" @click="emit('status', item.id, 'Cancelled')">Отменить</button>
            </template>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
.record-id { display: block; margin-top: 4px; color: #55606e; }
.description { min-width: 220px; max-width: 320px; white-space: pre-wrap; overflow-wrap: anywhere; }
select, button { margin: 3px; padding: 6px; font: inherit; }
.table-wrap {
  overflow-x: auto;
  background: #fff;
  border: 1px solid #d5dbe3;
  border-radius: 4px;
}

table {
  width: 100%;
  font-size: 14px;
  border-collapse: collapse;
}

th,
td {
  padding: 11px 14px;
  text-align: left;
  border-bottom: 1px solid #e4e8ee;
}

th {
  font-weight: 600;
  color: #3a4552;
  background: #f1f4f8;
}

tbody tr:last-child td {
  border-bottom: 0;
}

.nowrap {
  white-space: nowrap;
}

.status {
  display: inline-block;
  padding: 3px 8px;
  font-size: 13px;
  border: 1px solid;
  border-radius: 4px;
}

.status-New {
  color: #1f4f8b;
  background: #e9f1fb;
}

.status-InProgress {
  color: #7a4d00;
  background: #fdf3df;
}

.status-Closed {
  color: #1d6336;
  background: #e6f4ea;
}

.status-Cancelled {
  color: #5a6470;
  background: #eef0f3;
}
</style>
