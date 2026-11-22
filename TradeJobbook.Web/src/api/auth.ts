import { ApiError, apiRequest, clearAntiforgeryToken, postJson } from './client.ts'
import type { ChangePasswordRequest, CurrentUserResponse } from './types.ts'

/** GET /api/auth/me — the signed-in user, or null if there is no valid session. */
export async function getCurrentUser(signal?: AbortSignal): Promise<CurrentUserResponse | null> {
  try {
    return await apiRequest<CurrentUserResponse>('/api/auth/me', { signal }, { quietUnauthorized: true })
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return null
    }
    throw error
  }
}

/** POST /api/auth/login — signs in and sets the HttpOnly session cookie. */
export async function login(email: string, password: string): Promise<CurrentUserResponse> {
  // Antiforgery tokens are tied to who is signed in: use a fresh one for signing in,
  // and fetch another for the next request now that the user has changed.
  clearAntiforgeryToken()
  try {
    return await postJson<CurrentUserResponse>('/api/auth/login', { email, password }, { quietUnauthorized: true })
  } finally {
    clearAntiforgeryToken()
  }
}

/** POST /api/auth/logout — ends the session. The token is cleared even if the request fails. */
export async function logout(): Promise<void> {
  try {
    await postJson<void>('/api/auth/logout', {}, { quietUnauthorized: true })
  } finally {
    clearAntiforgeryToken()
  }
}

/**
 * POST /api/auth/change-password — the session continues (its 8-hour limit still counts from sign-in).
 * Passwords are passed straight through and never kept by this code.
 */
export function changePassword(request: ChangePasswordRequest): Promise<CurrentUserResponse> {
  return postJson<CurrentUserResponse>('/api/auth/change-password', request)
}
