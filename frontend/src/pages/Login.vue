<script setup>
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { login } from '../api/auth.js'
import { setSession } from '../auth/session.js'

defineOptions({ name: 'LoginPage' })
const username = ref('')
const password = ref('')
const errorMessage = ref('')
const isSubmitting = ref(false)
const router = useRouter()
const route = useRoute()
async function submitLogin() {
  if (isSubmitting.value) return
  isSubmitting.value = true
  errorMessage.value = ''
  try {
    setSession(await login(username.value.trim(), password.value))
    password.value = ''
    const redirect = route.query.redirect
    await router.replace(redirect === '/new' ? '/new' : '/')
  } catch (error) {
    errorMessage.value = error?.message || 'Не удалось подключиться к серверу.'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<template>
  <main class="main">
    <section class="form-section">
      <h1>Вход</h1>
      <p class="hint">Войдите под своей учётной записью.</p>

      <form @submit.prevent="submitLogin">
        <div class="field">
          <label for="login">Логин</label>
          <input id="login" v-model="username" name="login" type="text" autocomplete="username" required maxlength="256">
        </div>

        <div class="field">
          <label for="password">Пароль</label>
          <input id="password" v-model="password" name="password" type="password" autocomplete="current-password" required maxlength="128">
        </div>

        <button type="submit" class="primary" :disabled="isSubmitting">{{ isSubmitting ? 'Входим…' : 'Войти' }}</button>
        <p v-if="errorMessage" class="notice" role="alert">{{ errorMessage }}</p>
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
