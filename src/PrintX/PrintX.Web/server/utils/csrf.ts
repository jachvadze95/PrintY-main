import { createError, getRequestHeader, type H3Event } from 'h3'

/** The static header the app's own client sends (ADR 0019, decision 4). */
export const csrfHeader = 'x-printx-request'

/**
 * CSRF checks for `/api/**` and `POST /auth/logout`. Call before anything reads the session,
 * so a cross-site request gets 403 whether or not the user is signed in.
 *
 * 1. `X-PrintX-Request: 1` must be present. A cross-site page can only send a custom header
 *    after a CORS preflight, and the BFF answers no preflight and sends no CORS headers, so
 *    the header proves the request came from our own origin (RFC 10017 §6.1.3.3.2).
 * 2. Our extra layer: a state-changing request (not GET or HEAD) must carry `Origin` equal to
 *    the app origin, or, without `Origin`, `Sec-Fetch-Site: same-origin`.
 */
export function assertSameOriginRequest(event: H3Event, appOrigin: string): void {
  if (getRequestHeader(event, csrfHeader) !== '1') {
    throw forbidden('missing request header')
  }
  if (event.method === 'GET' || event.method === 'HEAD') {
    return
  }
  const origin = getRequestHeader(event, 'origin')
  if (origin !== undefined) {
    if (origin !== new URL(appOrigin).origin) {
      throw forbidden('cross-origin request')
    }
    return
  }
  if (getRequestHeader(event, 'sec-fetch-site') !== 'same-origin') {
    throw forbidden('request origin unknown')
  }
}

function forbidden(reason: string) {
  return createError({ statusCode: 403, statusMessage: 'Forbidden', data: { reason } })
}
