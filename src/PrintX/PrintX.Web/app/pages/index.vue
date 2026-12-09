<script setup lang="ts">
import { UiPageHeader } from '@printverse/frontend-shared'

const { t } = useI18n()

useHead({ title: () => t('app.name') })
</script>

<template>
  <section>
    <UiPageHeader :title="t('home.title')" />
    <p>{{ t('home.intro') }}</p>
  </section>
</template>
