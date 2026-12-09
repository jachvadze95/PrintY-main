// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { describe, expect, it } from 'vitest'
import UiLink from './UiLink.vue'

// Stands in for NuxtLink or RouterLink: takes `to` and renders an anchor.
const FakeRouterLink = defineComponent({
  props: { to: { type: String, required: true } },
  setup(props, { slots }) {
    return () => h('a', { href: props.to, 'data-router-link': '' }, slots.default?.())
  },
})

describe('UiLink', () => {
  it('renders an anchor with the given href and slot text', () => {
    const link = mount(UiLink, { attrs: { href: '/shop' }, slots: { default: 'Shop' } })

    expect(link.element.tagName).toBe('A')
    expect(link.attributes('href')).toBe('/shop')
    expect(link.text()).toBe('Shop')
    expect(link.classes()).toContain('ui-link--default')
  })

  it('renders a passed link component and forwards its props', () => {
    const link = mount(UiLink, {
      props: { as: FakeRouterLink },
      attrs: { to: '/profile' },
      slots: { default: 'Profile' },
    })

    const anchor = link.get('a[data-router-link]')
    expect(anchor.attributes('href')).toBe('/profile')
    expect(anchor.text()).toBe('Profile')
    expect(anchor.classes()).toContain('ui-link')
  })

  it('renders the plain variant', () => {
    const link = mount(UiLink, { props: { variant: 'plain' }, attrs: { href: '/' } })

    expect(link.classes()).toContain('ui-link--plain')
  })
})
