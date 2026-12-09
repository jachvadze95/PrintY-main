import { reactive, readonly } from 'vue'
import type { AuthClient, AuthState } from './auth-client'

export interface FakeSession {
  name: string
  subject: string
  accessToken: string
}

export interface FakeAuthClientOptions {
  /** Session that `init()` restores. Omit to start signed out. */
  session?: FakeSession
  /** Makes every token refresh fail, as when the Keycloak session has ended. */
  refreshFails?: boolean
}

/** In-memory `AuthClient` for tests. Records sign-in and sign-out calls. */
export class FakeAuthClient implements AuthClient {
  readonly signInCalls: (string | undefined)[] = []
  signOutCalls = 0
  refreshFails: boolean

  private readonly mutableState = reactive<AuthState>({ status: 'unknown' })
  private readonly initialSession: FakeSession | undefined
  private accessToken: string | undefined

  readonly state = readonly(this.mutableState)

  constructor(options: FakeAuthClientOptions = {}) {
    this.initialSession = options.session
    this.refreshFails = options.refreshFails ?? false
  }

  async init(): Promise<void> {
    if (this.initialSession) {
      this.start(this.initialSession)
    } else {
      this.clear()
    }
  }

  async signIn(returnPath?: string): Promise<void> {
    this.signInCalls.push(returnPath)
  }

  async signOut(): Promise<void> {
    this.signOutCalls += 1
    this.clear()
  }

  async getAccessToken(): Promise<string | undefined> {
    if (this.refreshFails) {
      this.clear()
    }
    return this.accessToken
  }

  private start(session: FakeSession): void {
    this.accessToken = session.accessToken
    Object.assign(this.mutableState, {
      status: 'signedIn',
      name: session.name,
      subject: session.subject,
    })
  }

  private clear(): void {
    this.accessToken = undefined
    Object.assign(this.mutableState, { status: 'signedOut', name: undefined, subject: undefined })
  }
}
