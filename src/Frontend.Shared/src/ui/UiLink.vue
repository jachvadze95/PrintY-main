<script setup lang="ts">
import type { Component } from 'vue'

export type UiLinkVariant = 'default' | 'plain'

// `as` takes a router link component (NuxtLink, RouterLink) so the kit needs no router.
// Attributes such as `href` or `to` fall through to the rendered element.
const { as = 'a', variant = 'default' } = defineProps<{
  as?: string | Component
  variant?: UiLinkVariant
}>()
</script>

<template>
  <component :is="as" class="ui-link" :class="`ui-link--${variant}`">
    <slot />
  </component>
</template>

<style scoped>
.ui-link--default {
  color: var(--color-primary);
  text-decoration: underline;
}

.ui-link--default:hover {
  color: var(--color-primary-hover);
}

.ui-link--plain {
  color: inherit;
  text-decoration: none;
}

.ui-link--plain:hover {
  text-decoration: underline;
}
</style>
