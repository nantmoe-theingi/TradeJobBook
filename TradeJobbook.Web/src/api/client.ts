// One place for all HTTP calls to the TradeJobbook API.
// URLs are relative (/api/...): in development the Vite proxy forwards them to the API.

/** The Problem Details (RFC 9457) body the API returns for errors. */
interface ProblemDetails {
  title?: string
  status?: number
  detail?: string
  traceId?: string
  /** Present on ASP.NET validation errors, e.g. { "CustomerId": ["The CustomerId field is required."] }. */
  errors?: Record<string, string[]>
}

/** An API call that failed. `message` is suitable to show to the administrator. */
export class ApiError extends Error {
  /** HTTP status code, or 0 if the API could not be reached at all. */
  readonly status: number
  /** Field-level validation messages keyed by field name; empty for other errors. */
  readonly fieldErrors: Record<string, string[]>
  /** Server trace ID, useful for matching a reported error to the API logs. */
  readonly traceId: string | undefined

  constructor(message: string, status: number, fieldErrors: Record<string, string[]> = {}, traceId?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
    this.traceId = traceId
  }
}

const UNREACHABLE_MESSAGE = 'Could not reach the TradeJobbook API. Check that it is running and try again.'

/**
 * Sends a request and returns the parsed JSON body.
 * Throws ApiError for network failures and for any non-2xx response.
 *
 * The response body is cast to T, not checked: TypeScript types do not validate data at runtime.
 */
export async function apiRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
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
    throw await toApiError(response)
  }

  return (await response.json()) as T
}

/** Sends a JSON body with POST. */
export function postJson<T>(path: string, body: unknown): Promise<T> {
  return apiRequest<T>(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
}

/** Sends multipart/form-data with POST. The browser sets the Content-Type and boundary itself. */
export function postForm<T>(path: string, form: FormData): Promise<T> {
  return apiRequest<T>(path, { method: 'POST', body: form })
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

  return new ApiError(message, response.status, fieldErrors, problem?.traceId)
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
