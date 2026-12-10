import { describe, expect, it } from 'vitest'
import { OidcError } from '../utils/oidc-client'
import { createOpenidOidcClient } from '../utils/openid-oidc-client'

// A stand-in Keycloak behind openid-client's customFetch: discovery and the token endpoint.
// No network. openid-client validates the ID token's claims (iss, aud, exp, nonce); the
// signature check is not needed for a token received directly from the token endpoint.

const issuer = 'https://keycloak.test/realms/printverse'
const clientId = 'printx-web'
const clientSecret = 'test-client-secret'
const redirectUri = 'https://printx.example/auth/callback'

const base64url = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url')

function idToken(claims: Record<string, unknown>) {
  const now = Math.floor(Date.now() / 1000)
  const payload = { iss: issuer, aud: clientId, sub: 'user-1', iat: now, exp: now + 300, ...claims }
  return `${base64url({ alg: 'RS256', typ: 'JWT', kid: 'k1' })}.${base64url(payload)}.c2ln`
}

type TokenAnswer = (body: URLSearchParams) => Response | Promise<Response>

function keycloak(answer: TokenAnswer, issuerUrl = issuer) {
  const requests: { url: string; body: URLSearchParams; authorization: string | null }[] = []
  const fetch = async (input: string | URL | Request, init?: RequestInit) => {
    const request = new Request(input, init)
    const url = new URL(request.url)
    if (url.pathname.endsWith('/.well-known/openid-configuration')) {
      return Response.json({
        issuer: issuerUrl,
        authorization_endpoint: `${issuerUrl}/protocol/openid-connect/auth`,
        token_endpoint: `${issuerUrl}/protocol/openid-connect/token`,
        end_session_endpoint: `${issuerUrl}/protocol/openid-connect/logout`,
        jwks_uri: `${issuerUrl}/protocol/openid-connect/certs`,
        id_token_signing_alg_values_supported: ['RS256'],
        code_challenge_methods_supported: ['S256'],
      })
    }
    const body = new URLSearchParams(await request.text())
    requests.push({ url: request.url, body, authorization: request.headers.get('authorization') })
    return answer(body)
  }
  return { fetch: fetch as typeof globalThis.fetch, requests }
}

const tokenResponse = (extra: Record<string, unknown> = {}) =>
  Response.json({
    access_token: 'access-1',
    token_type: 'Bearer',
    expires_in: 300,
    refresh_token: 'refresh-1',
    refresh_expires_in: 1800,
    ...extra,
  })

function client(fetch: typeof globalThis.fetch, now = () => Date.UTC(2026, 11, 9, 12)) {
  return createOpenidOidcClient({ issuer, clientId, clientSecret, fetch, now })
}

async function signIn(answer: (nonce: string) => Response) {
  const { fetch, requests } = keycloak(() => answer(pending.nonce))
  const oidc = client(fetch)
  const pending = await oidc.createAuthorization(redirectUri)
  const callback = new URL(`${redirectUri}?code=the-code&state=${pending.state}`)
  return { oidc, pending, callback, requests }
}

describe('openid-client adapter', () => {
  it('builds an authorization URL with S256 PKCE, state and nonce', async () => {
    const oidc = client(keycloak(() => tokenResponse()).fetch)

    const { url, state, nonce, codeVerifier } = await oidc.createAuthorization(redirectUri)

    expect(url.origin + url.pathname).toBe(`${issuer}/protocol/openid-connect/auth`)
    expect(Object.fromEntries(url.searchParams)).toMatchObject({
      client_id: clientId,
      response_type: 'code',
      redirect_uri: redirectUri,
      scope: 'openid profile email',
      code_challenge_method: 'S256',
      state,
      nonce,
    })
    expect(url.searchParams.get('code_challenge')).toMatch(/^[\w-]{43}$/)
    expect(url.searchParams.get('code_challenge')).not.toBe(codeVerifier)
    expect(url.searchParams.has('code_verifier')).toBe(false)
  })

  it('creates new random checks for every sign-in', async () => {
    const oidc = client(keycloak(() => tokenResponse()).fetch)

    const [a, b] = [
      await oidc.createAuthorization(redirectUri),
      await oidc.createAuthorization(redirectUri),
    ]

    expect(a.state).not.toBe(b.state)
    expect(a.nonce).not.toBe(b.nonce)
    expect(a.codeVerifier).not.toBe(b.codeVerifier)
  })

  it('exchanges the code with the verifier and the client secret and maps the tokens', async () => {
    const { oidc, pending, callback, requests } = await signIn((nonce) =>
      tokenResponse({
        id_token: idToken({ nonce, name: 'Ada Lovelace', email: 'ada@example.com' }),
      }),
    )

    const tokens = await oidc.completeAuthorization(callback, pending)

    const [request] = requests
    expect(request!.body.get('grant_type')).toBe('authorization_code')
    expect(request!.body.get('code')).toBe('the-code')
    expect(request!.body.get('code_verifier')).toBe(pending.codeVerifier)
    const sentSecret =
      request!.body.get('client_secret') ??
      Buffer.from(request!.authorization!.replace('Basic ', ''), 'base64').toString()
    expect(sentSecret).toContain(clientSecret)
    expect(tokens).toMatchObject({
      accessToken: 'access-1',
      accessTokenExpiresAt: Date.UTC(2026, 11, 9, 12) + 300_000,
      refreshToken: 'refresh-1',
      refreshTokenExpiresAt: Date.UTC(2026, 11, 9, 12) + 1_800_000,
      claims: { sub: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' },
    })
  })

  it('rejects a callback whose state does not match', async () => {
    const { oidc, pending, requests } = await signIn((nonce) =>
      tokenResponse({ id_token: idToken({ nonce }) }),
    )
    const forged = new URL(`${redirectUri}?code=the-code&state=someone-elses-state`)

    await expect(oidc.completeAuthorization(forged, pending)).rejects.toMatchObject({
      kind: 'rejected',
    })
    expect(requests).toEqual([])
  })

  it('rejects an ID token with the wrong nonce', async () => {
    const { oidc, pending, callback } = await signIn(() =>
      tokenResponse({ id_token: idToken({ nonce: 'replayed-nonce' }) }),
    )

    await expect(oidc.completeAuthorization(callback, pending)).rejects.toMatchObject({
      kind: 'rejected',
    })
  })

  it('rejects a token response without an ID token', async () => {
    const { oidc, pending, callback } = await signIn(() => tokenResponse())

    await expect(oidc.completeAuthorization(callback, pending)).rejects.toBeInstanceOf(OidcError)
  })

  it('rejects an ID token for another client', async () => {
    const { oidc, pending, callback } = await signIn((nonce) =>
      tokenResponse({ id_token: idToken({ nonce, aud: 'printy-admin' }) }),
    )

    await expect(oidc.completeAuthorization(callback, pending)).rejects.toMatchObject({
      kind: 'rejected',
    })
  })

  it('rejects an expired ID token', async () => {
    const past = Math.floor(Date.now() / 1000) - 3600
    const { oidc, pending, callback } = await signIn((nonce) =>
      tokenResponse({ id_token: idToken({ nonce, iat: past - 300, exp: past }) }),
    )

    await expect(oidc.completeAuthorization(callback, pending)).rejects.toMatchObject({
      kind: 'rejected',
    })
  })

  it('rejects an ID token from another issuer', async () => {
    const { oidc, pending, callback } = await signIn((nonce) =>
      tokenResponse({
        id_token: idToken({ nonce, iss: 'https://evil.example/realms/printverse' }),
      }),
    )

    await expect(oidc.completeAuthorization(callback, pending)).rejects.toMatchObject({
      kind: 'rejected',
    })
  })

  it('rejects a refreshed ID token for another client', async () => {
    const { fetch } = keycloak(() => tokenResponse({ id_token: idToken({ aud: 'printy-admin' }) }))

    await expect(client(fetch).refresh('refresh-1')).rejects.toMatchObject({ kind: 'rejected' })
  })

  it('refreshes with the refresh token', async () => {
    const { fetch, requests } = keycloak(() => tokenResponse({ access_token: 'access-2' }))

    const tokens = await client(fetch).refresh('refresh-1')

    expect(requests[0]!.body.get('grant_type')).toBe('refresh_token')
    expect(requests[0]!.body.get('refresh_token')).toBe('refresh-1')
    expect(tokens.accessToken).toBe('access-2')
  })

  it('reports invalid_grant when Keycloak ended the session', async () => {
    const { fetch } = keycloak(() =>
      Response.json(
        { error: 'invalid_grant', error_description: 'Session not active' },
        { status: 400 },
      ),
    )

    await expect(client(fetch).refresh('refresh-1')).rejects.toMatchObject({
      kind: 'invalid_grant',
    })
  })

  it.each([
    ['a JSON 503', () => Response.json({ error: 'temporarily_unavailable' }, { status: 503 })],
    ['an HTML 502', () => new Response('<html>Bad gateway</html>', { status: 502 })],
    [
      'a network failure',
      () => {
        throw new TypeError('fetch failed')
      },
    ],
  ])('reports unavailable for %s', async (_, answer) => {
    const { fetch } = keycloak(answer)

    await expect(client(fetch).refresh('refresh-1')).rejects.toMatchObject({ kind: 'unavailable' })
  })

  it('reports other refusals as rejected', async () => {
    const { fetch } = keycloak(() => Response.json({ error: 'invalid_client' }, { status: 401 }))

    await expect(client(fetch).refresh('refresh-1')).rejects.toMatchObject({ kind: 'rejected' })
  })

  const leaky = `refresh-1 the-code ${clientSecret} ${issuer}/protocol/openid-connect/token`

  it.each([
    [
      'invalid_grant',
      () => Response.json({ error: 'invalid_grant', error_description: leaky }, { status: 400 }),
    ],
    [
      'another 400 error',
      () => Response.json({ error: 'invalid_request', error_description: leaky }, { status: 400 }),
    ],
    ['an HTML 502', () => new Response(`<html>${leaky}</html>`, { status: 502 })],
    [
      'a network failure',
      () => {
        throw new TypeError(`fetch failed: ${leaky}`)
      },
    ],
  ])('never puts a token, code, secret or URL in the message for %s', async (_, answer) => {
    const { fetch } = keycloak(answer)
    const forbidden = new RegExp(`refresh-1|the-code|${clientSecret}|https?:`)

    const refreshError = await client(fetch)
      .refresh('refresh-1')
      .catch((caught: unknown) => caught)
    const { oidc, pending, callback } = await signIn(() => answer())
    const grantError = await oidc
      .completeAuthorization(callback, pending)
      .catch((caught: unknown) => caught)

    for (const error of [refreshError, grantError]) {
      expect(error).toBeInstanceOf(OidcError)
      expect((error as Error).message).not.toMatch(forbidden)
      expect((error as Error).cause).toBeUndefined()
    }
  })

  it('builds the end-session URL with id_token_hint and the post-logout redirect', async () => {
    const oidc = client(keycloak(() => tokenResponse()).fetch)

    const url = await oidc.endSessionUrl('id-token-1', 'https://printx.example/')

    expect(url.origin + url.pathname).toBe(`${issuer}/protocol/openid-connect/logout`)
    expect(Object.fromEntries(url.searchParams)).toEqual({
      client_id: clientId,
      id_token_hint: 'id-token-1',
      post_logout_redirect_uri: 'https://printx.example/',
    })
  })

  it('accepts an http issuer on localhost only', async () => {
    const local = 'http://localhost:18080/realms/printverse'
    const localClient = createOpenidOidcClient({
      issuer: local,
      clientId,
      clientSecret,
      fetch: keycloak(() => tokenResponse(), local).fetch,
    })
    const remoteClient = createOpenidOidcClient({
      issuer: 'http://keycloak.test/realms/printverse',
      clientId,
      clientSecret,
      fetch: keycloak(() => tokenResponse(), 'http://keycloak.test/realms/printverse').fetch,
    })

    await expect(localClient.createAuthorization(redirectUri)).resolves.toBeDefined()
    await expect(remoteClient.createAuthorization(redirectUri)).rejects.toMatchObject({
      kind: 'rejected',
    })
  })

  it('retries discovery after a failure', async () => {
    let calls = 0
    const { fetch: answering } = keycloak(() => tokenResponse())
    const flaky = (async (input: string | URL | Request, init?: RequestInit) => {
      if (++calls === 1) throw new TypeError('fetch failed')
      return answering(input, init)
    }) as typeof globalThis.fetch
    const oidc = client(flaky)

    await expect(oidc.createAuthorization(redirectUri)).rejects.toMatchObject({
      kind: 'unavailable',
    })
    await expect(oidc.createAuthorization(redirectUri)).resolves.toBeDefined()
  })
})
