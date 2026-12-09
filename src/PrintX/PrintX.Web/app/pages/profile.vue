<script setup lang="ts">
import { UiPageHeader } from '@printverse/frontend-shared'
import { useAuth } from '~/features/auth/use-auth'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const auth = useAuth()

useHead({ title: () => t('profile.title') })
</script>

<template>
  <section>
    <UiPageHeader :title="t('profile.title')" />
    <p>{{ t('profile.signedInAs', { name: auth.state.name }) }}</p>
  </section>
</template>
