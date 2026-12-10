import { reactive, readonly } from 'vue'
import type { AuthClient, AuthState } from './auth-client'

export interface FakeSession {
  name: string
  subject: string
}

export interface FakeAuthClientOptions {
  /** Session that `init()` restores. Omit to start signed out. */
  session?: FakeSession
}

/** In-memory `AuthClient` for tests. Records sign-in, sign-out and 401 calls. */
export class FakeAuthClient implements AuthClient {
  readonly signInCalls: (string | undefined)[] = []
  readonly unauthorizedCalls: (string | undefined)[] = []
  signOutCalls = 0

  private readonly mutableState = reactive<AuthState>({ status: 'unknown' })
  private readonly initialSession: FakeSession | undefined

  readonly state = readonly(this.mutableState)

  constructor(options: FakeAuthClientOptions = {}) {
    this.initialSession = options.session
  }

  async init(): Promise<void> {
    if (this.initialSession) {
      Object.assign(this.mutableState, {
        status: 'signedIn',
        name: this.initialSession.name,
        subject: this.initialSession.subject,
      })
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

  async handleUnauthorized(returnPath?: string): Promise<void> {
    this.unauthorizedCalls.push(returnPath)
    this.clear()
  }

  private clear(): void {
    Object.assign(this.mutableState, { status: 'signedOut', name: undefined, subject: undefined })
  }
}
