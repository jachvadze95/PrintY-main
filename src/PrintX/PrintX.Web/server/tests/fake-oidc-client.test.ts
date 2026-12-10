import { describe, expect, it } from 'vitest'
import { displayName } from '../utils/oidc-client'
import { FakeOidcClient } from './fake-oidc-client'

const redirectUri = 'https://printx.example/auth/callback'

describe('FakeOidcClient', () => {
  it('completes a sign-in only with the checks it issued', async () => {
    const oidc = new FakeOidcClient()
    const pending = await oidc.createAuthorization(redirectUri)

    const tokens = await oidc.completeAuthorization(
      oidc.callbackUrl(redirectUri, pending.state),
      pending,
    )

    expect(tokens.claims?.sub).toBe('user-1')
    expect(oidc.completedCodes).toEqual([`code-${pending.state}`])
  })

  it.each([
    ['state', { state: 'state-other' }],
    ['nonce', { nonce: 'nonce-other' }],
    ['verifier', { codeVerifier: 'verifier-other' }],
  ])('rejects a wrong %s', async (_, change) => {
    const oidc = new FakeOidcClient()
    const pending = await oidc.createAuthorization(redirectUri)

    await expect(
      oidc.completeAuthorization(oidc.callbackUrl(redirectUri, pending.state), {
        ...pending,
        ...change,
      }),
    ).rejects.toMatchObject({ kind: 'rejected' })
  })

  it('does not accept the same authorization twice', async () => {
    const oidc = new FakeOidcClient()
    const pending = await oidc.createAuthorization(redirectUri)
    const callback = oidc.callbackUrl(redirectUri, pending.state)
    await oidc.completeAuthorization(callback, pending)

    await expect(oidc.completeAuthorization(callback, pending)).rejects.toMatchObject({
      kind: 'rejected',
    })
  })
})

describe('displayName', () => {
  it.each([
    [{ sub: 's', name: 'Ada', preferred_username: 'ada', email: 'a@x' }, 'Ada'],
    [{ sub: 's', name: '', preferred_username: 'ada', email: 'a@x' }, 'ada'],
    [{ sub: 's', email: 'a@x' }, 'a@x'],
    [{ sub: 's' }, undefined],
    [undefined, undefined],
  ])('picks name, then preferred_username, then email (%j)', (claims, expected) => {
    expect(displayName(claims)).toBe(expected)
  })
})
