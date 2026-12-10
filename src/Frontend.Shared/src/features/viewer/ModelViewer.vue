<script setup lang="ts">
import { TresCanvas } from '@tresjs/core'
import type { BufferGeometry } from 'three'
import { onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import ModelViewerScene from './ModelViewerScene.vue'
import { loadStl, type StlSource } from './stl'

// Shows one STL with orbit, zoom and pan. The caller supplies the texts so the kit stays
// independent of an i18n layer. Browser only: render it inside <ClientOnly> under SSR.
const props = defineProps<{
  /** STL bytes, or a URL to fetch them from. */
  source: StlSource
  /** Accessible name of the focusable 3D view; say how to move in it. */
  label: string
  /** Shown while the file loads. */
  loadingText: string
  /** Shown when the file cannot be read. */
  errorText: string
}>()

const emit = defineEmits<{
  loaded: []
  failed: [error: unknown]
}>()

type State = 'loading' | 'ready' | 'error'
const state = ref<State>('loading')
const geometry = shallowRef<BufferGeometry>()
let run = 0

watch(
  () => props.source,
  async (source) => {
    const current = ++run
    state.value = 'loading'
    try {
      const next = await loadStl(source)
      if (current !== run) {
        next.dispose()
        return
      }
      geometry.value?.dispose()
      geometry.value = next
      state.value = 'ready'
      emit('loaded')
    } catch (error) {
      if (current !== run) return
      geometry.value?.dispose()
      geometry.value = undefined
      state.value = 'error'
      emit('failed', error)
    }
  },
  { immediate: true },
)

onBeforeUnmount(() => {
  run++
  geometry.value?.dispose()
})
</script>

<template>
  <div class="model-viewer">
    <p v-if="state === 'loading'" role="status" class="model-viewer__message">
      {{ loadingText }}
    </p>
    <p v-else-if="state === 'error'" role="alert" class="model-viewer__message">
      {{ errorText }}
    </p>
    <div v-else-if="geometry" class="model-viewer__canvas">
      <TresCanvas render-mode="on-demand">
        <ModelViewerScene :geometry="geometry" :label="label" />
      </TresCanvas>
    </div>
  </div>
</template>

<style scoped>
.model-viewer {
  position: relative;
  min-height: 24rem;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background-color: var(--color-bg-surface);
}

.model-viewer__canvas {
  position: absolute;
  inset: 0;
  overflow: hidden;
  border-radius: inherit;
}

.model-viewer__message {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: inherit;
  margin: 0;
  color: var(--color-text-muted);
}

/* The wrapper clips the canvas, so the focus ring is drawn inside it. */
.model-viewer__canvas :deep(canvas:focus-visible) {
  outline: 2px solid var(--color-focus-ring);
  outline-offset: -2px;
}

[role='alert'].model-viewer__message {
  color: var(--color-text);
}
</style>
