const probeOrigin = 'http://return-path.invalid'

/**
 * Keeps a post-sign-in return path on this site (no open redirect). Anything that is not a
 * same-origin, `/`-relative path becomes `/`.
 */
export function safeReturnPath(path: string | undefined): string {
  if (!path || !path.startsWith('/') || path.startsWith('//') || path.includes('\\')) {
    return '/'
  }
  // The URL parser drops tabs and newlines the way browsers do, so `/\t/evil` cannot sneak through.
  const url = new URL(path, probeOrigin)
  if (url.origin !== probeOrigin) {
    return '/'
  }
  return `${url.pathname}${url.search}${url.hash}`
}

/** The BFF sign-in route for a return path, which is made safe first (ADR 0019). */
export function signInUrl(returnPath: string | undefined): string {
  return `/auth/login?returnTo=${encodeURIComponent(safeReturnPath(returnPath))}`
}
