<script setup lang="ts">
const { title } = defineProps<{ title: string }>()

defineSlots<{
  eyebrow?: () => unknown
  actions?: () => unknown
}>()
</script>

<template>
  <div class="ui-page-header">
    <div class="ui-page-header__text">
      <p v-if="$slots.eyebrow" class="ui-page-header__eyebrow">
        <slot name="eyebrow" />
      </p>
      <h1 class="ui-page-header__title">{{ title }}</h1>
    </div>
    <div v-if="$slots.actions" class="ui-page-header__actions">
      <slot name="actions" />
    </div>
  </div>
</template>

<style scoped>
.ui-page-header {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  justify-content: space-between;
  gap: var(--space-4);
  margin-bottom: var(--space-6);
}

.ui-page-header__text {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
}

.ui-page-header__eyebrow {
  margin: 0;
  font-family: var(--font-mono);
  font-size: var(--text-xs);
  letter-spacing: var(--tracking-label);
  text-transform: uppercase;
  color: var(--color-text-muted);
}

.ui-page-header__title {
  margin: 0;
  font-size: var(--text-3xl);
  font-weight: var(--font-weight-bold);
}

.ui-page-header__actions {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-2);
}
</style>
