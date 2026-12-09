<script setup>
import AppHeader from './components/AppHeader.vue'
</script>

<template>
  <div class="layout">
    <AppHeader />
    <router-view />
  </div>
</template>

<style scoped>
.layout {
  min-height: 100vh;
}
</style>
