import { apiRequest, postJson } from './client.ts'
import type { Id, PropertyResponse, RegisterPropertyRequest } from './types.ts'

const propertiesPath = (customerId: Id) => `/api/customers/${encodeURIComponent(customerId)}/properties`

/** GET /api/customers/{customerId}/properties */
export function listProperties(customerId: Id, signal?: AbortSignal): Promise<PropertyResponse[]> {
  return apiRequest<PropertyResponse[]>(propertiesPath(customerId), { signal })
}

/** POST /api/customers/{customerId}/properties */
export function registerProperty(customerId: Id, request: RegisterPropertyRequest): Promise<PropertyResponse> {
  return postJson<PropertyResponse>(propertiesPath(customerId), request)
}
