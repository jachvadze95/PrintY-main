// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import UiButton from './UiButton.vue'

describe('UiButton', () => {
  it('renders a real button that does not submit forms by default', () => {
    const button = mount(UiButton, { slots: { default: 'Save' } })

    expect(button.element.tagName).toBe('BUTTON')
    expect(button.attributes('type')).toBe('button')
    expect(button.text()).toBe('Save')
  })

  it('is primary unless told otherwise', () => {
    const button = mount(UiButton)

    expect(button.classes()).toContain('ui-button--primary')
  })

  it.each(['primary', 'secondary', 'ghost'] as const)('renders the %s variant', (variant) => {
    const button = mount(UiButton, { props: { variant } })

    expect(button.classes()).toContain(`ui-button--${variant}`)
  })

  it('passes the button type through', () => {
    const button = mount(UiButton, { props: { type: 'submit' } })

    expect(button.attributes('type')).toBe('submit')
  })

  it('emits clicks and passes attributes such as aria-label through', async () => {
    let clicks = 0
    const button = mount(UiButton, {
      attrs: { 'aria-label': 'Close', onClick: () => clicks++ },
    })

    await button.trigger('click')

    expect(clicks).toBe(1)
    expect(button.attributes('aria-label')).toBe('Close')
  })

  it('does not fire clicks when disabled', async () => {
    let clicks = 0
    const button = mount(UiButton, { attrs: { disabled: true, onClick: () => clicks++ } })

    await button.trigger('click')

    expect((button.element as HTMLButtonElement).disabled).toBe(true)
    expect(clicks).toBe(0)
  })
})
