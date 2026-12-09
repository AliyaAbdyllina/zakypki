<script setup>
defineProps({
  items: { type: Array, required: true },
})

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
          <th scope="col">Материал</th>
          <th scope="col">Исполнитель</th>
          <th scope="col">Статус</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="item in items" :key="item.id">
          <td class="nowrap">{{ item.number }}</td>
          <td>{{ item.title }}</td>
          <td>№ {{ item.materialId }}</td>
          <td>{{ item.assigneeUserId === null ? 'Не назначен' : `№ ${item.assigneeUserId}` }}</td>
          <td class="nowrap">
            <span class="status" :class="`status-${item.status}`">
              {{ statusLabels[item.status] }} ({{ item.status }})
            </span>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style scoped>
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
