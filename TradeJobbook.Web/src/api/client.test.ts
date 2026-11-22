import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  ApiError,
  apiRequest,
  clearAntiforgeryToken,
  deleteRequest,
  postForm,
  postJson,
  putJson,
  setUnauthorizedListener,
} from './client.ts'

type FetchArgs = [input: RequestInfo | URL, init?: RequestInit]

/** Replaces the global fetch with a stand-in that returns (or throws) what each test needs. */
function stubFetch(implementation: (...args: FetchArgs) => Promise<Response>) {
  const fetchStandIn = vi.fn(implementation)
  vi.stubGlobal('fetch', fetchStandIn)
  return fetchStandIn
}

/** A stand-in that hands out antiforgery tokens "token-1", "token-2", … and answers other URLs with `handler`. */
function stubFetchWithAntiforgery(handler: (...args: FetchArgs) => Promise<Response>) {
  let issued = 0
  return stubFetch(async (input, init) =>
    String(input) === '/api/auth/antiforgery' ? jsonResponse({ token: `token-${++issued}` }) : handler(input, init),
  )
}

function jsonResponse(body: unknown, status = 200, contentType = 'application/json') {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}

function problem(status: number, title: string, detail?: string) {
  return jsonResponse({ title, status, detail }, status, 'application/problem+json')
}

function headerOf(init: RequestInit | undefined, name: string): string | undefined {
  return (init?.headers as Record<string, string> | undefined)?.[name]
}

/** Calls to URLs other than the antiforgery endpoint. */
function apiCalls(fetchStandIn: ReturnType<typeof stubFetch>) {
  return fetchStandIn.mock.calls.filter(([input]) => String(input) !== '/api/auth/antiforgery')
}

async function captureError(promise: Promise<unknown>): Promise<unknown> {
  try {
    await promise
  } catch (error) {
    return error
  }
  throw new Error('Expected the request to fail, but it succeeded.')
}

beforeEach(() => {
  // The client keeps the antiforgery token and the listener between calls; start each test clean.
  clearAntiforgeryToken()
  setUnauthorizedListener(null)
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('apiRequest', () => {
  it('returns the parsed JSON body and asks for JSON', async () => {
    const fetchStandIn = stubFetch(async () => jsonResponse([{ id: '1', name: 'Plumbing' }]))

    const result = await apiRequest<{ id: string; name: string }[]>('/api/trade-types')

    expect(result).toEqual([{ id: '1', name: 'Plumbing' }])
    const [url, init] = fetchStandIn.mock.calls[0]
    expect(url).toBe('/api/trade-types')
    expect(init?.headers).toMatchObject({ Accept: 'application/json' })
  })

  it('passes options such as the abort signal through to fetch', async () => {
    const fetchStandIn = stubFetch(async () => jsonResponse([]))
    const controller = new AbortController()

    await apiRequest('/api/customers?search=jane', { signal: controller.signal })

    expect(fetchStandIn.mock.calls[0][1]?.signal).toBe(controller.signal)
  })

  it('returns undefined for 204 No Content', async () => {
    stubFetch(async () => new Response(null, { status: 204 }))

    expect(await apiRequest('/api/auth/logout')).toBeUndefined()
  })

  it('does not send an antiforgery token on GET requests', async () => {
    const fetchStandIn = stubFetch(async () => jsonResponse([]))

    await apiRequest('/api/trade-types')

    expect(fetchStandIn).toHaveBeenCalledTimes(1)
    expect(headerOf(fetchStandIn.mock.calls[0][1], 'X-XSRF-TOKEN')).toBeUndefined()
  })
})

describe('postJson and postForm', () => {
  it('postJson fetches an antiforgery token and sends it with a JSON POST', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () => jsonResponse({ id: 'new' }, 201))

    const result = await postJson<{ id: string }>('/api/customers', { firstName: 'Jane' })

    expect(result).toEqual({ id: 'new' })
    expect(fetchStandIn.mock.calls[0][0]).toBe('/api/auth/antiforgery')
    const [url, init] = apiCalls(fetchStandIn)[0]
    expect(url).toBe('/api/customers')
    expect(init?.method).toBe('POST')
    expect(init?.headers).toMatchObject({
      'Content-Type': 'application/json',
      Accept: 'application/json',
      'X-XSRF-TOKEN': 'token-1',
    })
    expect(init?.body).toBe('{"firstName":"Jane"}')
  })

  it('postForm sends FormData with the token and leaves the Content-Type for the browser to set', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () => jsonResponse({ referenceNumber: 'SR-000001' }, 201))
    const form = new FormData()
    form.append('title', 'Blocked sink')

    await postForm('/api/service-requests', form)

    const init = apiCalls(fetchStandIn)[0][1]
    expect(init?.method).toBe('POST')
    expect(init?.body).toBe(form)
    expect(headerOf(init, 'X-XSRF-TOKEN')).toBe('token-1')
    expect(init?.headers).not.toHaveProperty('Content-Type')
  })

  it('reuses the same token for later requests', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () => jsonResponse({}, 201))

    await postJson('/api/customers', {})
    await postJson('/api/customers', {})

    expect(fetchStandIn.mock.calls.filter(([input]) => String(input) === '/api/auth/antiforgery')).toHaveLength(1)
    expect(apiCalls(fetchStandIn).map(([, init]) => headerOf(init, 'X-XSRF-TOKEN'))).toEqual(['token-1', 'token-1'])
  })

  it('fetches a new token after clearAntiforgeryToken (e.g. after signing in)', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () => jsonResponse({}, 201))

    await postJson('/api/customers', {})
    clearAntiforgeryToken()
    await postJson('/api/customers', {})

    expect(apiCalls(fetchStandIn).map(([, init]) => headerOf(init, 'X-XSRF-TOKEN'))).toEqual(['token-1', 'token-2'])
  })

  it('retries once with a fresh token when the server rejects the token', async () => {
    let attempts = 0
    const fetchStandIn = stubFetchWithAntiforgery(async () =>
      ++attempts === 1
        ? problem(400, 'Request verification failed.', 'The request could not be verified. Refresh the page and try again.')
        : jsonResponse({ id: 'new' }, 201),
    )

    const result = await postJson<{ id: string }>('/api/customers', { firstName: 'Jane' })

    expect(result).toEqual({ id: 'new' })
    expect(apiCalls(fetchStandIn).map(([, init]) => headerOf(init, 'X-XSRF-TOKEN'))).toEqual(['token-1', 'token-2'])
  })

  it('retries only once, then reports the verification failure', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () =>
      problem(400, 'Request verification failed.', 'The request could not be verified. Refresh the page and try again.'),
    )

    const error = (await captureError(postJson('/api/customers', {}))) as ApiError

    expect(error.message).toBe('The request could not be verified. Refresh the page and try again.')
    expect(apiCalls(fetchStandIn)).toHaveLength(2)
  })

  it('does not retry other 400 errors', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () =>
      problem(400, 'The request is invalid.', 'Postcode must be four digits.'),
    )

    const error = (await captureError(postJson('/api/customers/1/properties', {}))) as ApiError

    expect(error.message).toBe('Postcode must be four digits.')
    expect(apiCalls(fetchStandIn)).toHaveLength(1)
  })
})

describe('session ended (401)', () => {
  it('tells the listener when a normal request gets 401', async () => {
    const listener = vi.fn()
    setUnauthorizedListener(listener)
    stubFetch(async () => problem(401, 'Authentication required.', 'Sign in to continue.'))

    const error = await captureError(apiRequest('/api/trade-types'))

    expect(error).toBeInstanceOf(ApiError)
    expect(listener).toHaveBeenCalledTimes(1)
  })

  it('stays quiet for requests where 401 is expected (session check, sign-in)', async () => {
    const listener = vi.fn()
    setUnauthorizedListener(listener)
    stubFetch(async () => problem(401, 'Authentication required.', 'Sign in to continue.'))

    await captureError(apiRequest('/api/auth/me', {}, { quietUnauthorized: true }))

    expect(listener).not.toHaveBeenCalled()
  })

  it('does not call the listener for other errors', async () => {
    const listener = vi.fn()
    setUnauthorizedListener(listener)
    stubFetch(async () => problem(403, 'Access denied.', 'Your role does not have access to this resource.'))

    await captureError(apiRequest('/api/customers?search=a'))

    expect(listener).not.toHaveBeenCalled()
  })
})

describe('error responses become ApiError', () => {
  it('uses the Problem Details "detail" as the message', async () => {
    stubFetch(async () =>
      jsonResponse(
        { title: 'The request is invalid.', status: 400, detail: 'Postcode must be four digits.', traceId: '00-abc-01' },
        400,
        'application/problem+json',
      ),
    )

    const error = await captureError(apiRequest('/api/customers/1/properties'))

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      name: 'ApiError',
      message: 'Postcode must be four digits.',
      status: 400,
      traceId: '00-abc-01',
      title: 'The request is invalid.',
      fieldErrors: {},
    })
  })

  it('uses the first field error when there is no detail, and keeps all field errors', async () => {
    stubFetch(async () =>
      jsonResponse(
        {
          title: 'One or more validation errors occurred.',
          status: 400,
          errors: { CustomerId: ['The CustomerId field is required.'], Source: ['The Source field is required.'] },
        },
        400,
        'application/problem+json',
      ),
    )

    const error = (await captureError(apiRequest('/api/service-requests'))) as ApiError

    expect(error.message).toBe('The CustomerId field is required.')
    expect(error.fieldErrors).toEqual({
      CustomerId: ['The CustomerId field is required.'],
      Source: ['The Source field is required.'],
    })
  })

  it('uses the title when there is no detail or field error', async () => {
    stubFetch(async () => jsonResponse({ title: 'An unexpected error occurred.', status: 500 }, 500, 'application/problem+json'))

    const error = (await captureError(apiRequest('/api/customers'))) as ApiError

    expect(error.message).toBe('An unexpected error occurred.')
    expect(error.status).toBe(500)
  })

  it('falls back to a generic message when the error has no JSON body', async () => {
    stubFetch(async () => new Response('', { status: 404 }))

    const error = (await captureError(apiRequest('/api/does-not-exist'))) as ApiError

    expect(error.message).toBe('The request failed (HTTP 404).')
    expect(error.status).toBe(404)
  })

  it('falls back to a generic message when the JSON body cannot be read', async () => {
    stubFetch(async () => new Response('{ not json', { status: 502, headers: { 'Content-Type': 'application/json' } }))

    const error = (await captureError(apiRequest('/api/customers'))) as ApiError

    expect(error.message).toBe('The request failed (HTTP 502).')
  })
})

describe('network problems', () => {
  it('reports an unreachable API as ApiError with status 0', async () => {
    stubFetch(async () => {
      throw new TypeError('Failed to fetch')
    })

    const error = (await captureError(apiRequest('/api/trade-types'))) as ApiError

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(0)
    expect(error.message).toMatch(/^Could not reach the TradeJobbook API/)
  })

  it('passes a deliberately cancelled request through unchanged, not as ApiError', async () => {
    stubFetch(async () => {
      throw new DOMException('The operation was aborted.', 'AbortError')
    })

    const error = await captureError(apiRequest('/api/customers?search=jane'))

    expect(error).not.toBeInstanceOf(ApiError)
    expect(error).toBeInstanceOf(DOMException)
    expect((error as DOMException).name).toBe('AbortError')
  })

  it('tries to fetch the antiforgery token again after a failed attempt', async () => {
    let tokenRequests = 0
    stubFetch(async (input) => {
      if (String(input) === '/api/auth/antiforgery') {
        if (++tokenRequests === 1) {
          throw new TypeError('Failed to fetch')
        }
        return jsonResponse({ token: 'token-after-retry' })
      }
      return jsonResponse({}, 201)
    })

    await captureError(postJson('/api/customers', {}))
    await postJson('/api/customers', {})

    expect(tokenRequests).toBe(2)
  })
})

describe('putJson and deleteRequest', () => {
  it('putJson sends a JSON PUT with the antiforgery token', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () => jsonResponse({ ok: true }))

    await putJson('/api/work-orders/1', { title: 'Burst pipe' })

    const [input, init] = apiCalls(fetchStandIn)[0]
    expect(String(input)).toBe('/api/work-orders/1')
    expect(init?.method).toBe('PUT')
    expect(init?.body).toBe(JSON.stringify({ title: 'Burst pipe' }))
    expect(headerOf(init, 'Content-Type')).toBe('application/json')
    expect(headerOf(init, 'X-XSRF-TOKEN')).toBe('token-1')
  })

  it('deleteRequest sends a DELETE with the antiforgery token and returns undefined for 204', async () => {
    const fetchStandIn = stubFetchWithAntiforgery(async () => new Response(null, { status: 204 }))

    const result = await deleteRequest('/api/technicians/1/time-off/2')

    const [, init] = apiCalls(fetchStandIn)[0]
    expect(result).toBeUndefined()
    expect(init?.method).toBe('DELETE')
    expect(headerOf(init, 'X-XSRF-TOKEN')).toBe('token-1')
  })
})

describe('appointment conflicts', () => {
  it('keeps the conflicting appointments listed in a 409 response', async () => {
    const conflict = {
      appointmentId: 'a1',
      workOrderId: 'w1',
      workOrderReferenceNumber: 'WO-000001',
      startUtc: '2026-11-22T21:00:00Z',
      endUtc: '2026-11-22T22:00:00Z',
      reason: 'SkillRemoved',
    }
    stubFetchWithAntiforgery(async () =>
      jsonResponse(
        { title: 'The change conflicts with scheduled appointments.', status: 409, detail: 'Reassign it first.', conflictingAppointments: [conflict] },
        409,
        'application/problem+json',
      ),
    )

    const error = (await captureError(putJson('/api/technicians/1/skills', {}))) as ApiError

    expect(error.status).toBe(409)
    expect(error.message).toBe('Reassign it first.')
    expect(error.conflictingAppointments).toEqual([conflict])
  })

  it('has no conflicting appointments for other errors', async () => {
    stubFetch(async () => problem(404, 'Not found.', 'Missing.'))

    const error = (await captureError(apiRequest('/api/x'))) as ApiError

    expect(error.conflictingAppointments).toEqual([])
  })
})
