// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import UiPageHeader from './UiPageHeader.vue'

describe('UiPageHeader', () => {
  it('renders the title as the page heading', () => {
    const header = mount(UiPageHeader, { props: { title: 'Your models' } })

    expect(header.get('h1').text()).toBe('Your models')
  })

  it('leaves out the eyebrow and actions when no slot is given', () => {
    const header = mount(UiPageHeader, { props: { title: 'Your models' } })

    expect(header.find('.ui-page-header__eyebrow').exists()).toBe(false)
    expect(header.find('.ui-page-header__actions').exists()).toBe(false)
  })

  it('renders the eyebrow above the title and the actions', () => {
    const header = mount(UiPageHeader, {
      props: { title: 'Your models' },
      slots: { eyebrow: 'Library', actions: '<button type="button">Upload</button>' },
    })

    const eyebrow = header.get('.ui-page-header__eyebrow')
    expect(eyebrow.text()).toBe('Library')
    expect(eyebrow.element.compareDocumentPosition(header.get('h1').element)).toBe(
      Node.DOCUMENT_POSITION_FOLLOWING,
    )
    expect(header.get('.ui-page-header__actions button').text()).toBe('Upload')
  })
})
