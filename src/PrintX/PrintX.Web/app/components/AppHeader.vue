<script setup lang="ts">
import { UiButton, UiLink } from '@printverse/frontend-shared'
import { NuxtLink } from '#components'
import { useAuth } from '~/features/auth/use-auth'

const { t } = useI18n()
const route = useRoute()
const auth = useAuth()
</script>

<template>
  <header class="app-header">
    <UiLink
      :as="NuxtLink"
      to="/"
      variant="plain"
      class="app-header__brand"
      :aria-label="t('app.homeLink')"
    >
      {{ t('app.name') }}
    </UiLink>
    <nav class="app-header__nav" :aria-label="t('nav.label')">
      <!-- Session state exists only in the browser; the server renders a same-size placeholder. -->
      <ClientOnly>
        <template v-if="auth.state.status === 'signedIn'">
          <UiLink :as="NuxtLink" to="/profile">{{ auth.state.name ?? t('nav.profile') }}</UiLink>
          <UiButton variant="secondary" @click="auth.signOut()">{{ t('auth.signOut') }}</UiButton>
        </template>
        <UiButton
          v-else-if="auth.state.status === 'signedOut'"
          @click="auth.signIn(route.fullPath)"
        >
          {{ t('auth.signIn') }}
        </UiButton>
        <span v-else class="app-header__pending" />
        <template #fallback>
          <span class="app-header__pending" />
        </template>
      </ClientOnly>
    </nav>
  </header>
</template>

<style scoped>
.app-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--space-4);
  padding: var(--space-3) var(--space-6);
  border-bottom: 1px solid var(--color-border);
  background-color: var(--color-bg-surface);
}

.app-header__brand {
  font-family: var(--font-display);
  font-size: var(--text-xl);
  font-weight: var(--font-weight-bold);
}

.app-header__nav {
  display: flex;
  align-items: center;
  gap: var(--space-4);
  min-height: var(--size-control);
}

.app-header__pending {
  display: inline-block;
  min-width: var(--space-18);
}
</style>
