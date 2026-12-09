<script setup>
import { onMounted, ref } from 'vue'

const notice = ref('')
const titleInput = ref(null)

onMounted(() => {
  titleInput.value?.focus()
})

function showNotice(text) {
  notice.value = text
}
</script>

<template>
  <main class="main">
    <section class="form-section">
      <h1>Создать заявку</h1>
      <p class="hint">Макет формы, проверка и сохранение появятся в следующих работах.</p>

      <form @submit.prevent="showNotice('Это макет, заявка не сохранена. Сохранение в ЛР5.')">
        <div class="field">
          <label for="title">Заголовок, 5–80 символов</label>
          <input id="title" ref="titleInput" name="title" type="text" autofocus>
        </div>

        <div class="field">
          <label for="materialId">Номер материала</label>
          <input id="materialId" name="materialId" type="number">
        </div>

        <div class="field">
          <label for="description">Описание, 10–500 символов</label>
          <textarea id="description" name="description" rows="5"></textarea>
        </div>

        <button type="submit" class="primary">Создать</button>
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      </form>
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

.form-section {
  max-width: 560px;
}

form {
  padding: 24px;
  background: #fff;
  border: 1px solid #d5dbe3;
  border-radius: 4px;
}

.field {
  margin-bottom: 18px;
}

label {
  display: block;
  margin-bottom: 6px;
  font-size: 14px;
  font-weight: 600;
}

input,
textarea {
  box-sizing: border-box;
  width: 100%;
  padding: 9px 11px;
  font: inherit;
  font-size: 15px;
  color: inherit;
  background: #fff;
  border: 1px solid #aeb7c2;
  border-radius: 4px;
}

textarea {
  resize: vertical;
}

input:focus,
textarea:focus,
button:focus-visible {
  outline: 2px solid #2f6db5;
  outline-offset: 1px;
}

.primary {
  padding: 10px 20px;
  font: inherit;
  font-size: 15px;
  font-weight: 600;
  color: #fff;
  cursor: pointer;
  background: #1f3a5f;
  border: 1px solid #1f3a5f;
  border-radius: 4px;
}

.primary:hover {
  background: #2c4d7a;
}

.notice {
  padding: 10px 12px;
  margin: 16px 0 0;
  font-size: 14px;
  color: #1f4f8b;
  background: #e9f1fb;
  border: 1px solid #b9d2ef;
  border-radius: 4px;
}

@media (max-width: 600px) {
  .main {
    padding-right: 16px;
    padding-left: 16px;
  }
}
</style>
