import { apiRequest, postJson } from './client.ts'
import type { CustomerResponse, RegisterCustomerRequest } from './types.ts'

/** GET /api/customers?search=... — up to 20 matches on name, company, phone, or email. */
export function searchCustomers(search: string, signal?: AbortSignal): Promise<CustomerResponse[]> {
  return apiRequest<CustomerResponse[]>(`/api/customers?search=${encodeURIComponent(search)}`, { signal })
}

/** POST /api/customers */
export function registerCustomer(request: RegisterCustomerRequest): Promise<CustomerResponse> {
  return postJson<CustomerResponse>('/api/customers', request)
}
