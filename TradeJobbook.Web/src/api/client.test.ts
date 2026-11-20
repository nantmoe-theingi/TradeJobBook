import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest, postForm, postJson } from './client.ts'

/** Replaces the global fetch with a stand-in that returns (or throws) what each test needs. */
function stubFetch(implementation: (input: RequestInfo | URL, init?: RequestInit) => Promise<Response>) {
  const fetchStandIn = vi.fn(implementation)
  vi.stubGlobal('fetch', fetchStandIn)
  return fetchStandIn
}

function jsonResponse(body: unknown, status = 200, contentType = 'application/json') {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}

async function captureError(promise: Promise<unknown>): Promise<unknown> {
  try {
    await promise
  } catch (error) {
    return error
  }
  throw new Error('Expected the request to fail, but it succeeded.')
}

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
})

describe('postJson and postForm', () => {
  it('postJson sends a JSON body with POST', async () => {
    const fetchStandIn = stubFetch(async () => jsonResponse({ id: 'new' }, 201))

    const result = await postJson<{ id: string }>('/api/customers', { firstName: 'Jane' })

    expect(result).toEqual({ id: 'new' })
    const init = fetchStandIn.mock.calls[0][1]
    expect(init?.method).toBe('POST')
    expect(init?.headers).toMatchObject({ 'Content-Type': 'application/json', Accept: 'application/json' })
    expect(init?.body).toBe('{"firstName":"Jane"}')
  })

  it('postForm sends FormData and leaves the Content-Type for the browser to set', async () => {
    const fetchStandIn = stubFetch(async () => jsonResponse({ referenceNumber: 'SR-000001' }, 201))
    const form = new FormData()
    form.append('title', 'Blocked sink')

    await postForm('/api/service-requests', form)

    const init = fetchStandIn.mock.calls[0][1]
    expect(init?.method).toBe('POST')
    expect(init?.body).toBe(form)
    expect(init?.headers).not.toHaveProperty('Content-Type')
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
})
