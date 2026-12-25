<script setup>
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { createTicket, getMaterials } from '../api/tickets.js'
import { items, replaceItems } from '../ticketsStore.js'

const router = useRouter()
const title = ref('')
const materialId = ref('')
const description = ref('')
const errors = ref({})
const submitError = ref('')
const isSubmitting = ref(false)
const titleInput = ref(null)
const materials = ref([])

onMounted(async () => {
  titleInput.value?.focus()
  try { materials.value = await getMaterials() }
  catch (error) { submitError.value = error.message || 'Не удалось загрузить материалы.' }
})

async function submitForm() {
  if (isSubmitting.value) return

  const trimmedTitle = title.value.trim()
  const nextErrors = {}

  if (trimmedTitle.length < 5 || trimmedTitle.length > 80) {
    nextErrors.title = 'Введите заголовок длиной от 5 до 80 символов.'
  }

  if (!Number.isInteger(materialId.value) || materialId.value <= 0) {
    nextErrors.materialId = 'Введите целый номер материала больше нуля.'
  }

  if (description.value.length < 10 || description.value.length > 500 || !description.value.trim()) {
    nextErrors.description = 'Введите описание длиной от 10 до 500 символов.'
  }

  errors.value = nextErrors
  submitError.value = ''
  if (Object.keys(nextErrors).length > 0) return

  isSubmitting.value = true
  try {
    const createdTicket = await createTicket({
      title: trimmedTitle,
      materialId: materialId.value,
      description: description.value,
    })

    replaceItems([...items.value, createdTicket])
    await router.push('/')
  } catch (error) {
    if (error?.data?.errors)
      errors.value = Object.fromEntries(Object.entries(error.data.errors).map(([field, messages]) => [field, [].concat(messages).join(' ')]))
    submitError.value = error?.kind === 'http'
      ? error.message
      : 'Не удалось отправить заявку. Проверьте соединение и попробуйте ещё раз.'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<template>
  <main class="main">
    <section class="form-section">
      <h1>Создать заявку</h1>
      <p class="hint">Данные заявки отправляются через API.</p>

      <form @submit.prevent="submitForm">
        <p v-if="submitError" class="field-error" role="alert">{{ submitError }}</p>
        <div class="field">
          <label for="title">Заголовок, 5–80 символов</label>
          <input
            id="title"
            v-model="title"
            ref="titleInput"
            name="title"
            type="text"
            autofocus
            :aria-invalid="Boolean(errors.title)"
            :aria-describedby="errors.title ? 'title-error' : undefined"
          >
          <p v-if="errors.title" id="title-error" class="field-error" role="alert">{{ errors.title }}</p>
        </div>

        <div class="field">
          <label for="materialId">Материал</label>
          <select
            id="materialId"
            v-model.number="materialId"
            name="materialId"
            :aria-invalid="Boolean(errors.materialId)"
            :aria-describedby="errors.materialId ? 'materialId-error' : undefined"
          >
            <option disabled value="">Выберите материал</option>
            <option v-for="material in materials" :key="material.id" :value="material.id">{{ material.name }}</option>
          </select>
          <p v-if="errors.materialId" id="materialId-error" class="field-error" role="alert">{{ errors.materialId }}</p>
        </div>

        <div class="field">
          <label for="description">Описание, 10–500 символов</label>
          <textarea
            id="description"
            v-model="description"
            name="description"
            rows="5"
            :aria-invalid="Boolean(errors.description)"
            :aria-describedby="errors.description ? 'description-error' : undefined"
          ></textarea>
          <p v-if="errors.description" id="description-error" class="field-error" role="alert">{{ errors.description }}</p>
        </div>

        <button type="submit" class="primary" :disabled="isSubmitting">
          {{ isSubmitting ? 'Создаём…' : 'Создать' }}
        </button>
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
select,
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

.field-error {
  margin: 6px 0 0;
  font-size: 14px;
  color: #a12622;
}

@media (max-width: 600px) {
  .main {
    padding-right: 16px;
    padding-left: 16px;
  }
}
</style>
