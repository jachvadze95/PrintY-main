// @vitest-environment nuxt
import { mountSuspended } from '@nuxt/test-utils/runtime'
import { describe, expect, it, vi } from 'vitest'
import ViewerPage from './viewer.vue'

// WebGL is not available here; the kit's own tests cover the viewer.
vi.mock('@printverse/frontend-shared/viewer', () => ({
  ModelViewer: { props: ['source'], template: '<div class="stub">{{ source.byteLength }}</div>' },
}))

describe('viewer page', () => {
  it('asks for an STL file and says none is chosen yet', async () => {
    const page = await mountSuspended(ViewerPage)

    expect(page.get('h1').text()).toBe('3D viewer')
    expect(page.get('input[type="file"]').attributes('accept')).toContain('.stl')
    expect(page.text()).toContain('No file chosen yet.')
  })

  it('refuses a file over 50 MB without reading it', async () => {
    const page = await mountSuspended(ViewerPage)
    const arrayBuffer = vi.fn()
    const file = { name: 'big.stl', size: 50 * 1024 * 1024 + 1, arrayBuffer }
    const input = page.get('input[type="file"]')
    Object.defineProperty(input.element, 'files', { value: [file] })

    await input.trigger('change')

    expect(page.get('[role="alert"]').text()).toBe(
      'This file is larger than 50 MB. Choose a smaller STL file.',
    )
    expect(arrayBuffer).not.toHaveBeenCalled()
    expect(page.find('.stub').exists()).toBe(false)
  })
})
