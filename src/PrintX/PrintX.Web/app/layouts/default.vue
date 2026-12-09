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
  padding: var(--space-6);
}

/* Visually hidden until focused, but still read and reachable by keyboard. */
.skip-link:not(:focus) {
  position: absolute;
  overflow: hidden;
  white-space: nowrap;
  clip-path: inset(50%);
}

.skip-link:focus {
  padding: var(--space-2) var(--space-4);
  background-color: var(--color-bg-surface);
  color: var(--color-primary);
}
</style>
