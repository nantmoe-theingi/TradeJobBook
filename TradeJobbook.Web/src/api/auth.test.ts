import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getCurrentUser, login, logout } from './auth.ts'
import { ApiError, clearAntiforgeryToken, postJson, setUnauthorizedListener } from './client.ts'

const user = { id: 'user-1', email: 'admin@example.co.nz', displayName: 'Aroha Admin', roles: ['Administrator'] }

function jsonResponse(body: unknown, status = 200, contentType = 'application/json') {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}

function unauthorized() {
  return jsonResponse({ title: 'Authentication required.', status: 401, detail: 'Sign in to continue.' }, 401, 'application/problem+json')
}

/** Hands out tokens "token-1", "token-2", … and answers other URLs with `handler`. Records the token each POST carried. */
function stubApi(handler: (url: string) => Response) {
  let issued = 0
  const tokensSent: Record<string, (string | undefined)[]> = {}
  const fetchStandIn = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input)
    if (url === '/api/auth/antiforgery') {
      return jsonResponse({ token: `token-${++issued}` })
    }
    if (init?.method === 'POST') {
      ;(tokensSent[url] ??= []).push((init.headers as Record<string, string>)['X-XSRF-TOKEN'])
    }
    return handler(url)
  })
  vi.stubGlobal('fetch', fetchStandIn)
  return { tokensSent }
}

beforeEach(() => {
  clearAntiforgeryToken()
  setUnauthorizedListener(null)
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('getCurrentUser', () => {
  it('returns the signed-in user', async () => {
    stubApi(() => jsonResponse(user))

    expect(await getCurrentUser()).toEqual(user)
  })

  it('returns null when there is no session, without reporting a session ended', async () => {
    const listener = vi.fn()
    setUnauthorizedListener(listener)
    stubApi(() => unauthorized())

    expect(await getCurrentUser()).toBeNull()
    expect(listener).not.toHaveBeenCalled()
  })

  it('still reports other failures, such as the API being unreachable', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => {
      throw new TypeError('Failed to fetch')
    }))

    await expect(getCurrentUser()).rejects.toBeInstanceOf(ApiError)
  })
})

describe('login', () => {
  it('signs in with a fresh token, then makes the next request fetch another token', async () => {
    const { tokensSent } = stubApi((url) => (url === '/api/auth/login' ? jsonResponse(user) : jsonResponse({}, 201)))

    await postJson('/api/customers', {}) // a token from before signing in (token-1)
    const signedIn = await login('admin@example.co.nz', 'Correct-Horse-42')
    await postJson('/api/customers', {})

    expect(signedIn).toEqual(user)
    expect(tokensSent['/api/auth/login']).toEqual(['token-2'])
    expect(tokensSent['/api/customers']).toEqual(['token-1', 'token-3'])
  })

  it('reports a failed sign-in with the server message, without reporting a session ended', async () => {
    const listener = vi.fn()
    setUnauthorizedListener(listener)
    stubApi(() =>
      jsonResponse(
        { title: 'Sign-in failed.', status: 401, detail: 'Invalid email or password, or too many attempts. Please try again later.' },
        401,
        'application/problem+json',
      ),
    )

    await expect(login('admin@example.co.nz', 'wrong')).rejects.toMatchObject({
      status: 401,
      message: 'Invalid email or password, or too many attempts. Please try again later.',
    })
    expect(listener).not.toHaveBeenCalled()
  })
})

describe('logout', () => {
  it('ends the session and makes the next request fetch a new token', async () => {
    const { tokensSent } = stubApi((url) => (url === '/api/auth/logout' ? new Response(null, { status: 204 }) : jsonResponse({}, 201)))

    await postJson('/api/customers', {})
    await logout()
    await postJson('/api/customers', {})

    expect(tokensSent['/api/auth/logout']).toEqual(['token-1'])
    expect(tokensSent['/api/customers']).toEqual(['token-1', 'token-2'])
  })

  it('clears the token even when the server cannot be told', async () => {
    const { tokensSent } = stubApi((url) => (url === '/api/auth/logout' ? unauthorized() : jsonResponse({}, 201)))

    await postJson('/api/customers', {})
    await expect(logout()).rejects.toBeInstanceOf(ApiError)
    await postJson('/api/customers', {})

    expect(tokensSent['/api/customers']).toEqual(['token-1', 'token-2'])
  })
})
