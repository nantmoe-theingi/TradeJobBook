import { apiRequest, postJson } from './client.ts'
import type {
  ConvertServiceRequestRequest,
  Id,
  ServiceRequestDetailsResponse,
  ServiceRequestStatus,
  ServiceRequestSummaryResponse,
  WorkOrderResponse,
} from './types.ts'

/** GET /api/service-requests — the 200 most recent requests, newest first, optionally one status only. */
export function listServiceRequests(status: ServiceRequestStatus | null, signal?: AbortSignal): Promise<ServiceRequestSummaryResponse[]> {
  const query = status ? `?status=${encodeURIComponent(status)}` : ''
  return apiRequest<ServiceRequestSummaryResponse[]>(`/api/service-requests${query}`, { signal })
}

/** GET /api/service-requests/{id} */
export function getServiceRequest(id: Id, signal?: AbortSignal): Promise<ServiceRequestDetailsResponse> {
  return apiRequest<ServiceRequestDetailsResponse>(`/api/service-requests/${encodeURIComponent(id)}`, { signal })
}

/** The URL of one of a request's photos, for an <img> or a link (the session cookie is sent automatically). */
export function attachmentUrl(requestId: Id, attachmentId: Id): string {
  return `/api/service-requests/${encodeURIComponent(requestId)}/attachments/${encodeURIComponent(attachmentId)}`
}

/** POST /api/service-requests/{id}/review */
export function reviewServiceRequest(id: Id, note: string | null): Promise<ServiceRequestDetailsResponse> {
  return postJson<ServiceRequestDetailsResponse>(`/api/service-requests/${encodeURIComponent(id)}/review`, { note })
}

/** POST /api/service-requests/{id}/convert — returns the new Draft work order. */
export function convertServiceRequest(id: Id, corrections: ConvertServiceRequestRequest): Promise<WorkOrderResponse> {
  return postJson<WorkOrderResponse>(`/api/service-requests/${encodeURIComponent(id)}/convert`, corrections)
}
