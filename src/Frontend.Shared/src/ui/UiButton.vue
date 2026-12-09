<script setup lang="ts">
export type UiButtonVariant = 'primary' | 'secondary' | 'ghost'

const { variant = 'primary', type = 'button' } = defineProps<{
  variant?: UiButtonVariant
  type?: 'button' | 'submit' | 'reset'
}>()
</script>

<template>
  <button :type="type" class="ui-button" :class="`ui-button--${variant}`">
    <slot />
  </button>
</template>

<style scoped>
.ui-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: var(--space-2);
  min-height: var(--size-control);
  padding: 0 var(--space-4);
  border: 1px solid transparent;
  border-radius: var(--radius-md);
  font-family: inherit;
  font-size: var(--text-md);
  font-weight: var(--font-weight-semibold);
  line-height: var(--leading-snug);
  cursor: pointer;
  transition:
    background-color var(--motion-fast) var(--motion-easing),
    color var(--motion-fast) var(--motion-easing);
}

.ui-button--primary {
  background-color: var(--color-primary);
  color: var(--color-on-primary);
}

.ui-button--primary:hover:not(:disabled) {
  background-color: var(--color-primary-hover);
}

.ui-button--secondary {
  background-color: var(--color-bg-surface);
  border-color: var(--color-border);
  color: var(--color-text);
}

.ui-button--secondary:hover:not(:disabled),
.ui-button--ghost:hover:not(:disabled) {
  background-color: var(--color-bg-raised);
}

.ui-button--ghost {
  background-color: transparent;
  color: var(--color-text);
}

.ui-button:disabled {
  background-color: var(--color-bg-raised);
  border-color: var(--color-border);
  color: var(--color-text-muted);
  cursor: not-allowed;
}

@media (prefers-reduced-motion: reduce) {
  .ui-button {
    transition: none;
  }
}
</style>
