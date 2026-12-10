<script setup lang="ts">
import { UiPageHeader } from '@printverse/frontend-shared'
import { ModelViewer } from '@printverse/frontend-shared/viewer'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()

// Refused before the file is read into memory.
const MAX_STL_MB = 50
const MAX_STL_BYTES = MAX_STL_MB * 1024 * 1024

// The file is read in the browser and never uploaded.
const source = shallowRef<ArrayBuffer>()
const fileName = ref<string>()
const readFailed = ref(false)
const tooLarge = ref(false)

async function onPick(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  if (!file) return
  readFailed.value = false
  tooLarge.value = file.size > MAX_STL_BYTES
  fileName.value = file.name
  if (tooLarge.value) {
    // Refused before reading: a huge file would exhaust the tab's memory.
    source.value = undefined
    return
  }
  try {
    source.value = await file.arrayBuffer()
  } catch {
    source.value = undefined
    readFailed.value = true
  }
}

useHead({ title: () => t('viewer.title') })
</script>

<template>
  <section class="viewer">
    <UiPageHeader :title="t('viewer.title')" />
    <p>{{ t('viewer.intro') }}</p>

    <label class="viewer__picker">
      <span>{{ t('viewer.chooseFile') }}</span>
      <input type="file" accept=".stl,model/stl,application/sla" @change="onPick" />
    </label>

    <p v-if="tooLarge" role="alert">{{ t('viewer.tooLarge', { max: MAX_STL_MB }) }}</p>
    <p v-else-if="readFailed" role="alert">{{ t('viewer.error') }}</p>
    <ClientOnly v-else-if="source">
      <p v-if="fileName" class="viewer__name">{{ fileName }}</p>
      <ModelViewer
        :source="source"
        :label="t('viewer.label', { name: fileName ?? '' })"
        :loading-text="t('viewer.loading')"
        :error-text="t('viewer.error')"
      />
    </ClientOnly>
    <p v-else class="viewer__empty">{{ t('viewer.empty') }}</p>
  </section>
</template>

<style scoped>
.viewer {
  display: flex;
  flex-direction: column;
  align-items: stretch;
  gap: var(--space-3);
}

.viewer__picker {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: var(--space-2);
  font-weight: var(--font-weight-semibold);
}

.viewer__name {
  margin: 0;
  font-family: var(--font-mono);
  color: var(--color-text-muted);
}

.viewer__empty {
  color: var(--color-text-muted);
}
</style>
