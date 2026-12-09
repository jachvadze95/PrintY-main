<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <header class="app-header">
    <NuxtLink to="/" class="app-header__brand" :aria-label="t('app.homeLink')">
      {{ t('app.name') }}
    </NuxtLink>
    <nav class="app-header__nav" :aria-label="t('nav.label')">
      <!-- Sign-in and sign-out controls arrive with the auth slice (#91b). -->
    </nav>
  </header>
</template>

<style scoped>
.app-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  padding: 0.75rem 1.5rem;
  border-bottom: 1px solid;
}

.app-header__brand {
  font-weight: 700;
  text-decoration: none;
  color: inherit;
}
</style>
