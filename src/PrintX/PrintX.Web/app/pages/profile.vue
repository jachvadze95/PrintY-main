<script setup lang="ts">
import { useAuth } from '~/features/auth/use-auth'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const auth = useAuth()

useHead({ title: () => t('profile.title') })
</script>

<template>
  <section>
    <h1>{{ t('profile.title') }}</h1>
    <p>{{ t('profile.signedInAs', { name: auth.state.name }) }}</p>
  </section>
</template>
