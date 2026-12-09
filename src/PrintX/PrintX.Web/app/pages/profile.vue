<script setup lang="ts">
import { UiButton, UiPageHeader } from '@printverse/frontend-shared'
import { useAuth } from '~/features/auth/use-auth'
import { useCurrentUser } from '~/features/profile/use-current-user'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const auth = useAuth()
const { data, pending, error, reload } = useCurrentUser()

useHead({ title: () => t('profile.title') })
</script>

<template>
  <section>
    <UiPageHeader :title="t('profile.title')" />
    <p>{{ t('profile.signedInAs', { name: auth.state.name }) }}</p>

    <p v-if="pending" role="status">{{ t('profile.loading') }}</p>
    <div v-else-if="error === 'unauthorized'" role="alert" class="profile__problem">
      <p>{{ t('profile.sessionExpired') }}</p>
      <UiButton @click="auth.signIn('/profile')">{{ t('auth.signInAgain') }}</UiButton>
    </div>
    <div v-else-if="error" role="alert" class="profile__problem">
      <p>{{ t('profile.loadFailed') }}</p>
      <UiButton variant="secondary" @click="reload()">{{ t('profile.retry') }}</UiButton>
    </div>
    <dl v-else-if="data" class="profile__details">
      <dt>{{ t('profile.subject') }}</dt>
      <dd class="profile__subject">{{ data.subject }}</dd>
      <dt>{{ t('profile.roles') }}</dt>
      <dd>
        <ul v-if="data.roles.length" class="profile__roles">
          <li v-for="role in data.roles" :key="role">{{ role }}</li>
        </ul>
        <span v-else>{{ t('profile.noRoles') }}</span>
      </dd>
    </dl>
  </section>
</template>

<style scoped>
.profile__problem {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: var(--space-3);
}

.profile__details {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: var(--space-2) var(--space-6);
  margin: 0;
}

.profile__details dt {
  color: var(--color-text-muted);
}

.profile__details dd {
  margin: 0;
}

.profile__subject {
  font-family: var(--font-mono);
}

.profile__roles {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-2);
  margin: 0;
  padding: 0;
  list-style: none;
}
</style>
