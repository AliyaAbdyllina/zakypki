<template>
  <header class="header">
    <div>
      <p class="system">Система управления заявками на закупку материалов</p>
      <p class="organization">АО «Кукморский завод Металлопосуды», отдел снабжения</p>
    </div>

    <nav aria-label="Экраны приложения" class="nav">
      <router-link to="/" class="nav-button">Список заявок</router-link>
      <router-link to="/new" class="nav-button">Создать заявку</router-link>
      <router-link to="/login" class="nav-button">Вход</router-link>
    </nav>
  </header>
</template>

<style scoped>
.header {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 12px 32px;
  padding: 14px 32px;
  color: #fff;
  background: #1f3a5f;
}

.system {
  margin: 0;
  font-size: 16px;
  font-weight: 600;
}

.organization {
  margin: 2px 0 0;
  font-size: 13px;
  color: #c9d6e6;
}

.nav {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}

.nav-button {
  padding: 8px 14px;
  font: inherit;
  font-size: 14px;
  color: #fff;
  cursor: pointer;
  background: transparent;
  border: 1px solid #5d7a9f;
  border-radius: 4px;
  text-decoration: none;
}

.nav-button:hover,
.nav-button.router-link-active {
  background: #2c4d7a;
}

.nav-button.router-link-exact-active {
  font-weight: 600;
  color: #1f3a5f;
  background: #fff;
  border-color: #fff;
}

@media (max-width: 600px) {
  .header {
    padding-right: 16px;
    padding-left: 16px;
  }
}
</style>
