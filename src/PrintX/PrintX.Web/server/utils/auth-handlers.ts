import { defineEventHandler, getQuery, sendRedirect, setResponseHeader } from 'h3'
import { safeReturnPath } from '../../app/features/auth/return-path'
import type { Bff } from './bff'
import { assertSameOriginRequest } from './csrf'
import { displayName, OidcError } from './oidc-client'
import {
  clearSessionCookie,
  clearTransaction,
  readSessionId,
  readTransaction,
  writeSessionId,
  writeTransaction,
} from './session-cookies'
import { newSessionId } from './session-store'

/**
 * The BFF's sign-in routes (ADR 0019, decisions 1 and 7). Each factory takes a getter for the
 * BFF so the route files stay one line and tests can pass fakes.
 */

const callbackPath = '/auth/callback'

/** `GET /auth/login?returnTo=`: starts the authorization code flow with PKCE. */
export function createLoginHandler(getBff: () => Bff) {
  return defineEventHandler(async (event) => {
    const bff = getBff()
    const returnTo = safeReturnPath(String(getQuery(event).returnTo ?? ''))
    const request = await bff.oidc.createAuthorization(new URL(callbackPath, bff.appOrigin).href)
    await writeTransaction(event, bff.settings, {
      state: request.state,
      nonce: request.nonce,
      codeVerifier: request.codeVerifier,
      returnTo,
    })
    setResponseHeader(event, 'cache-control', 'no-store')
    return sendRedirect(event, request.url.href, 302)
  })
}

/**
 * `GET /auth/callback`: checks state and nonce, exchanges the code, then starts a new session
 * with a new random id (no fixation). Any failure lands signed out on `/`, and the log line
 * holds no token, code or URL.
 */
export function createCallbackHandler(getBff: () => Bff) {
  return defineEventHandler(async (event) => {
    const bff = getBff()
    setResponseHeader(event, 'cache-control', 'no-store')
    const transaction = await readTransaction(event, bff.settings)
    clearTransaction(event, bff.settings)
    if (!transaction) {
      bff.log('Sign-in callback without a sign-in in progress.')
      return sendRedirect(event, '/', 302)
    }
    // The URL Keycloak redirected to, rebuilt on our own origin rather than the Host header.
    const callbackUrl = new URL(event.path, bff.appOrigin)
    try {
      const tokens = await bff.oidc.completeAuthorization(callbackUrl, transaction)
      if (!tokens.claims?.sub) {
        throw new OidcError('rejected', 'The ID token has no subject.')
      }
      const previous = await readSessionId(event, bff.settings)
      if (previous) {
        await bff.store.delete(previous)
      }
      const sessionId = newSessionId()
      await bff.store.create(sessionId, {
        tokens,
        subject: tokens.claims.sub,
        name: displayName(tokens.claims),
        createdAt: bff.now(),
      })
      await writeSessionId(event, bff.settings, sessionId)
      return sendRedirect(event, safeReturnPath(transaction.returnTo), 302)
    } catch (error) {
      const kind = error instanceof OidcError ? error.kind : 'unexpected'
      bff.log(`Sign-in failed (${kind}).`)
      return sendRedirect(event, '/', 302)
    }
  })
}

/** `GET /auth/session`: status, display name and subject only; never a token. */
export function createSessionHandler(getBff: () => Bff) {
  return defineEventHandler(async (event) => {
    const bff = getBff()
    setResponseHeader(event, 'cache-control', 'no-store')
    const sessionId = await readSessionId(event, bff.settings)
    const session = sessionId ? await bff.store.get(sessionId) : undefined
    if (!session) {
      return { status: 'signedOut' as const }
    }
    return { status: 'signedIn' as const, name: session.name, subject: session.subject }
  })
}

/**
 * `POST /auth/logout`: CSRF-checked; ends the local session and returns Keycloak's
 * end-session URL for the browser to navigate to, so the SSO session ends too.
 */
export function createLogoutHandler(getBff: () => Bff) {
  return defineEventHandler(async (event) => {
    const bff = getBff()
    assertSameOriginRequest(event, bff.appOrigin)
    setResponseHeader(event, 'cache-control', 'no-store')
    const sessionId = await readSessionId(event, bff.settings)
    const session = sessionId ? await bff.store.get(sessionId) : undefined
    if (sessionId) {
      await bff.store.delete(sessionId)
    }
    clearSessionCookie(event, bff.settings)
    const home = new URL('/', bff.appOrigin).href
    if (!session) {
      return { logoutUrl: home }
    }
    try {
      const url = await bff.oidc.endSessionUrl(session.tokens.idToken, home)
      return { logoutUrl: url.href }
    } catch {
      // Keycloak unreachable: the local session is already gone; the SSO session times out.
      bff.log('Logout: Keycloak end-session URL unavailable.')
      return { logoutUrl: home }
    }
  })
}
