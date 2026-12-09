// @vitest-environment nuxt
import { mountSuspended } from '@nuxt/test-utils/runtime'
import { describe, expect, it } from 'vitest'
import AppHeader from './AppHeader.vue'

describe('AppHeader', () => {
  it('links home with a translated accessible name', async () => {
    const header = await mountSuspended(AppHeader)

    const home = header.get('a[href="/"]')

    expect(home.attributes('aria-label')).toBe('PrintX home')
    expect(home.text()).toBe('PrintX')
  })

  it('labels the main navigation', async () => {
    const header = await mountSuspended(AppHeader)

    expect(header.get('nav').attributes('aria-label')).toBe('Main')
  })
})
