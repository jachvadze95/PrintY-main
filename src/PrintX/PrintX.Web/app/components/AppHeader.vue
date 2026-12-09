<script setup lang="ts">
import { useAuth } from '~/features/auth/use-auth'

const { t } = useI18n()
const route = useRoute()
const auth = useAuth()
</script>

<template>
  <header class="app-header">
    <NuxtLink to="/" class="app-header__brand" :aria-label="t('app.homeLink')">
      {{ t('app.name') }}
    </NuxtLink>
    <nav class="app-header__nav" :aria-label="t('nav.label')">
      <!-- Session state exists only in the browser; the server renders a same-size placeholder. -->
      <ClientOnly>
        <template v-if="auth.state.status === 'signedIn'">
          <NuxtLink to="/profile">{{ auth.state.name ?? t('nav.profile') }}</NuxtLink>
          <button type="button" @click="auth.signOut()">{{ t('auth.signOut') }}</button>
        </template>
        <button
          v-else-if="auth.state.status === 'signedOut'"
          type="button"
          @click="auth.signIn(route.fullPath)"
        >
          {{ t('auth.signIn') }}
        </button>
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
  gap: 1rem;
  padding: 0.75rem 1.5rem;
  border-bottom: 1px solid;
}

.app-header__brand {
  font-weight: 700;
  text-decoration: none;
  color: inherit;
}

.app-header__nav {
  display: flex;
  align-items: center;
  gap: 1rem;
  min-height: 2rem;
}

.app-header__pending {
  display: inline-block;
  min-width: 5rem;
}
</style>
