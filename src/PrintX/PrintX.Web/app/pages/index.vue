<script setup lang="ts">
const { t } = useI18n()

useHead({ title: () => t('app.name') })
</script>

<template>
  <section>
    <h1>{{ t('home.title') }}</h1>
    <p>{{ t('home.intro') }}</p>
  </section>
</template>
