import type { Ref } from 'vue'
import type { AuthClient, AuthState } from './auth-client'
import { signInUrl } from './return-path'

/** The `$fetch` shape this adapter needs, so tests can pass a stand-in. */
export type BffFetch = <T>(
  url: string,
  options?: { method?: 'POST'; headers?: Record<string, string> },
) => Promise<T>

export interface BffAuthDeps {
  /** Shared state (Nuxt `useState`): resolved on the server, then handed to the browser. */
  state: Ref<AuthState>
  /** Same-origin fetch; on the server it forwards the request's cookies. */
  fetch: BffFetch
  /** Full-page navigation to a URL (a BFF route or the identity provider). */
  navigate: (url: string) => Promise<unknown> | unknown
}

const signedOut: AuthState = { status: 'signedOut', name: undefined, subject: undefined }

/**
 * `AuthClient` on the Nuxt BFF routes: `GET /auth/session`, navigation to `/auth/login` and
 * `POST /auth/logout`. The browser holds only the httpOnly session cookie, which this class
 * cannot read; no token reaches it.
 */
export class BffAuthClient implements AuthClient {
  private loading: Promise<void> | undefined
  private redirecting = false

  constructor(private readonly deps: BffAuthDeps) {}

  get state(): Readonly<AuthState> {
    return this.deps.state.value
  }

  init(): Promise<void> {
    if (this.state.status !== 'unknown') {
      return Promise.resolve()
    }
    this.loading ??= this.load()
    return this.loading
  }

  async signIn(returnPath?: string): Promise<void> {
    await this.deps.navigate(signInUrl(returnPath))
  }

  async signOut(): Promise<void> {
    let logoutUrl: unknown
    try {
      const answer = await this.deps.fetch<{ logoutUrl?: unknown }>('/auth/logout', {
        method: 'POST',
        headers: { 'X-PrintX-Request': '1' },
      })
      logoutUrl = answer.logoutUrl
    } catch {
      // The session still exists on the server; stay signed in so the user can try again.
      console.error('[auth] Sign-out failed.')
      return
    }
    this.markSignedOut()
    await this.deps.navigate(typeof logoutUrl === 'string' ? logoutUrl : '/')
  }

  async handleUnauthorized(returnPath?: string): Promise<void> {
    this.markSignedOut()
    // Several calls can fail together; only the first one starts sign-in.
    if (this.redirecting) {
      return
    }
    this.redirecting = true
    await this.signIn(returnPath)
  }

  private async load(): Promise<void> {
    try {
      const session = await this.deps.fetch<Partial<AuthState>>('/auth/session')
      if (session.status === 'signedIn' && typeof session.subject === 'string') {
        this.deps.state.value = {
          status: 'signedIn',
          name: typeof session.name === 'string' ? session.name : undefined,
          subject: session.subject,
        }
        return
      }
    } catch {
      console.error('[auth] Session check failed.')
    }
    this.markSignedOut()
  }

  private markSignedOut(): void {
    this.deps.state.value = { ...signedOut }
  }
}
