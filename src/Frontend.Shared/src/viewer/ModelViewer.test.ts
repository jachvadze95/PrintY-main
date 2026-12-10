// @vitest-environment happy-dom
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import ModelViewer from './ModelViewer.vue'
import { binaryTriangle } from './fixtures'

// happy-dom has no WebGL: the canvas and the scene (which needs a live renderer) are stubs.
vi.mock('@tresjs/core', () => ({
  TresCanvas: defineComponent({
    setup:
      (_, { slots }) =>
      () =>
        h('canvas-stub', slots.default?.()),
  }),
}))
vi.mock('./ModelViewerScene.vue', () => ({
  default: defineComponent({
    props: { geometry: { type: Object, required: true } },
    setup: () => () => h('scene-stub'),
  }),
}))

const labels = {
  label: 'Model preview',
  loadingText: 'Loading the model…',
  errorText: 'This file cannot be shown.',
}

describe('ModelViewer', () => {
  it('shows a loading status, then the 3D view', async () => {
    const viewer = mount(ModelViewer, { props: { source: binaryTriangle(), ...labels } })

    expect(viewer.get('[role="status"]').text()).toBe(labels.loadingText)
    await flushPromises()

    expect(viewer.find('[role="status"]').exists()).toBe(false)
    expect(viewer.get('[role="group"]').attributes('aria-label')).toBe(labels.label)
    expect(viewer.find('scene-stub').exists()).toBe(true)
    expect(viewer.emitted('loaded')).toHaveLength(1)
  })

  it('shows an alert for an unreadable file', async () => {
    const viewer = mount(ModelViewer, {
      props: { source: new TextEncoder().encode('garbage').buffer as ArrayBuffer, ...labels },
    })
    await flushPromises()

    expect(viewer.get('[role="alert"]').text()).toBe(labels.errorText)
    expect(viewer.find('scene-stub').exists()).toBe(false)
    expect(viewer.emitted('failed')).toHaveLength(1)
  })

  it('recovers when a readable file replaces a broken one', async () => {
    const viewer = mount(ModelViewer, { props: { source: new ArrayBuffer(0), ...labels } })
    await flushPromises()
    expect(viewer.find('[role="alert"]').exists()).toBe(true)

    await viewer.setProps({ source: binaryTriangle() })
    await flushPromises()

    expect(viewer.find('[role="alert"]').exists()).toBe(false)
    expect(viewer.find('scene-stub').exists()).toBe(true)
  })
})
