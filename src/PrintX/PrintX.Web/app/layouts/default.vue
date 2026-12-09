<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <div class="layout">
    <a class="skip-link" href="#main">{{ t('app.skipToContent') }}</a>
    <AppHeader />
    <main id="main" class="layout__main" tabindex="-1">
      <slot />
    </main>
  </div>
</template>

<style scoped>
.layout {
  display: flex;
  flex-direction: column;
  min-height: 100vh;
}

.layout__main {
  flex: 1;
  padding: 1.5rem;
}

.skip-link {
  position: absolute;
  left: -10000px;
}

.skip-link:focus {
  position: static;
}
</style>
