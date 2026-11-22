// One place for all HTTP calls to the TradeJobbook API.
// URLs are relative (/api/...): in development the Vite proxy forwards them to the API, so the browser
// sees a single origin and sends the HttpOnly session cookie automatically. No token is stored by this code
// except the antiforgery token, which is kept in memory only.

/** The Problem Details (RFC 9457) body the API returns for errors. */
interface ProblemDetails {
  title?: string
  status?: number
  detail?: string
  traceId?: string
  /** Present on ASP.NET validation errors, e.g. { "CustomerId": ["The CustomerId field is required."] }. */
  errors?: Record<string, string[]>
  /** Present when a technician profile change conflicts with booked appointments (409). */
  conflictingAppointments?: ConflictingAppointment[]
}

/** A booked appointment that blocks a technician profile change, as listed in a 409 response. */
export interface ConflictingAppointment {
  appointmentId: string
  workOrderId: string
  workOrderReferenceNumber: string
  startUtc: string
  endUtc: string
  reason: 'SkillRemoved' | 'OutsideNewWorkingHours' | 'OverlapsTimeOff' | 'TechnicianDeactivated'
}

/** An API call that failed. `message` is suitable to show to the administrator. */
export class ApiError extends Error {
  /** HTTP status code, or 0 if the API could not be reached at all. */
  readonly status: number
  /** Field-level validation messages keyed by field name; empty for other errors. */
  readonly fieldErrors: Record<string, string[]>
  /** Server trace ID, useful for matching a reported error to the API logs. */
  readonly traceId: string | undefined
  /** The Problem Details title, e.g. "Request verification failed.". */
  readonly title: string | undefined
  /** The appointments that blocked a technician profile change; empty for other errors. */
  readonly conflictingAppointments: ConflictingAppointment[]

  constructor(
    message: string,
    status: number,
    fieldErrors: Record<string, string[]> = {},
    traceId?: string,
    title?: string,
    conflictingAppointments: ConflictingAppointment[] = [],
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
    this.traceId = traceId
    this.title = title
    this.conflictingAppointments = conflictingAppointments
  }
}

export interface RequestOptions {
  /**
   * Don't report a 401 as "the session has ended". Used by the session check and sign-in,
   * where 401 is an expected answer rather than a sign that a signed-in session expired.
   */
  quietUnauthorized?: boolean
}

const UNREACHABLE_MESSAGE = 'Could not reach the TradeJobbook API. Check that it is running and try again.'

const ANTIFORGERY_HEADER = 'X-XSRF-TOKEN'
const ANTIFORGERY_FAILURE_TITLE = 'Request verification failed.'

// The antiforgery token, in memory only. Fetched when first needed, and cleared on sign-in and sign-out
// because the server ties each token to the signed-in user.
let antiforgeryToken: Promise<string> | null = null

let unauthorizedListener: (() => void) | null = null

/** Called whenever a normal request gets 401, meaning the signed-in session has ended. */
export function setUnauthorizedListener(listener: (() => void) | null): void {
  unauthorizedListener = listener
}

/** Forgets the antiforgery token so the next state-changing request fetches a fresh one. */
export function clearAntiforgeryToken(): void {
  antiforgeryToken = null
}

/**
 * Sends a request and returns the parsed JSON body (or undefined for 204 No Content).
 * Throws ApiError for network failures and for any non-2xx response.
 *
 * The response body is cast to T, not checked: TypeScript types do not validate data at runtime.
 */
export async function apiRequest<T>(path: string, init: RequestInit = {}, options: RequestOptions = {}): Promise<T> {
  let response: Response

  try {
    response = await fetch(path, {
      ...init,
      headers: { Accept: 'application/json', ...init.headers },
    })
  } catch (error) {
    // Let callers ignore requests they cancelled themselves (e.g. a superseded search).
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    throw new ApiError(UNREACHABLE_MESSAGE, 0)
  }

  if (!response.ok) {
    const error = await toApiError(response)
    if (error.status === 401 && !options.quietUnauthorized) {
      unauthorizedListener?.()
    }
    throw error
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

/** Sends a JSON body with POST, including the antiforgery token. */
export function postJson<T>(path: string, body: unknown, options: RequestOptions = {}): Promise<T> {
  return sendStateChanging<T>(
    path,
    { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) },
    options,
  )
}

/** Sends a JSON body with PUT, including the antiforgery token. */
export function putJson<T>(path: string, body: unknown, options: RequestOptions = {}): Promise<T> {
  return sendStateChanging<T>(
    path,
    { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) },
    options,
  )
}

/** Sends a DELETE, including the antiforgery token. */
export function deleteRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  return sendStateChanging<T>(path, { method: 'DELETE' }, options)
}

/** Sends multipart/form-data with POST, including the antiforgery token. The browser sets the Content-Type and boundary. */
export function postForm<T>(path: string, form: FormData, options: RequestOptions = {}): Promise<T> {
  return sendStateChanging<T>(path, { method: 'POST', body: form }, options)
}

/**
 * Adds the antiforgery token to a state-changing request. If the server rejects the token (for example
 * because the session changed since it was fetched), fetches a fresh token and retries once.
 */
async function sendStateChanging<T>(path: string, init: RequestInit, options: RequestOptions): Promise<T> {
  try {
    return await apiRequest<T>(path, withAntiforgeryHeader(init, await getAntiforgeryToken()), options)
  } catch (error) {
    if (!(error instanceof ApiError && error.status === 400 && error.title === ANTIFORGERY_FAILURE_TITLE)) {
      throw error
    }
    clearAntiforgeryToken()
    return await apiRequest<T>(path, withAntiforgeryHeader(init, await getAntiforgeryToken()), options)
  }
}

function getAntiforgeryToken(): Promise<string> {
  if (antiforgeryToken === null) {
    const request = apiRequest<{ token: string }>('/api/auth/antiforgery', {}, { quietUnauthorized: true }).then(
      (response) => response.token,
    )
    // If fetching fails, don't keep the failed attempt; the next request tries again.
    request.catch(() => {
      if (antiforgeryToken === request) {
        antiforgeryToken = null
      }
    })
    antiforgeryToken = request
  }
  return antiforgeryToken
}

function withAntiforgeryHeader(init: RequestInit, token: string): RequestInit {
  return { ...init, headers: { ...init.headers, [ANTIFORGERY_HEADER]: token } }
}

async function toApiError(response: Response): Promise<ApiError> {
  const problem = await readProblemDetails(response)
  const fieldErrors = problem?.errors ?? {}
  const firstFieldError = Object.values(fieldErrors).flat()[0]

  const message =
    problem?.detail ??
    firstFieldError ??
    problem?.title ??
    `The request failed (HTTP ${response.status}).`

  return new ApiError(
    message,
    response.status,
    fieldErrors,
    problem?.traceId,
    problem?.title,
    problem?.conflictingAppointments ?? [],
  )
}

async function readProblemDetails(response: Response): Promise<ProblemDetails | null> {
  const contentType = response.headers.get('Content-Type') ?? ''

  if (!contentType.includes('json')) {
    return null
  }

  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return null
  }
}
