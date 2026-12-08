import { apiRequest, postJson, putJson } from './client.ts'
import type {
  EditWorkOrderRequest,
  Id,
  RescheduleAppointmentRequest,
  ScheduleAppointmentRequest,
  TechnicianOptionsResponse,
  WorkOrderResponse,
  WorkOrderStatus,
  WorkOrderSummaryResponse,
} from './types.ts'

const base = (id: Id) => `/api/work-orders/${encodeURIComponent(id)}`

/** GET /api/work-orders — the 200 most recent work orders, newest first, optionally one status only. */
export function listWorkOrders(status: WorkOrderStatus | null, signal?: AbortSignal): Promise<WorkOrderSummaryResponse[]> {
  const query = status ? `?status=${encodeURIComponent(status)}` : ''
  return apiRequest<WorkOrderSummaryResponse[]>(`/api/work-orders${query}`, { signal })
}

/** GET /api/work-orders/{id} */
export function getWorkOrder(id: Id, signal?: AbortSignal): Promise<WorkOrderResponse> {
  return apiRequest<WorkOrderResponse>(base(id), { signal })
}

/** PUT /api/work-orders/{id} — Draft only; 409 if someone else changed it since rowVersion. */
export function editWorkOrder(id: Id, request: EditWorkOrderRequest): Promise<WorkOrderResponse> {
  return putJson<WorkOrderResponse>(base(id), request)
}

/** GET /api/work-orders/{id}/technician-options — every technician's availability for the slot. */
export function getTechnicianOptions(
  id: Id,
  startUtc: string,
  durationMinutes: number,
  signal?: AbortSignal,
): Promise<TechnicianOptionsResponse> {
  const query = `?start=${encodeURIComponent(startUtc)}&durationMinutes=${durationMinutes}`
  return apiRequest<TechnicianOptionsResponse>(`${base(id)}/technician-options${query}`, { signal })
}

/** POST /api/work-orders/{id}/appointment — schedules a Draft work order. */
export function scheduleAppointment(id: Id, request: ScheduleAppointmentRequest): Promise<WorkOrderResponse> {
  return postJson<WorkOrderResponse>(`${base(id)}/appointment`, request)
}

/** PUT /api/work-orders/{id}/appointment — reschedules or reassigns; the old appointment is kept as cancelled. */
export function rescheduleAppointment(id: Id, request: RescheduleAppointmentRequest): Promise<WorkOrderResponse> {
  return putJson<WorkOrderResponse>(`${base(id)}/appointment`, request)
}

/** POST /api/work-orders/{id}/appointment/cancel — the work order returns to Draft. */
export function cancelAppointment(id: Id, reason: string): Promise<WorkOrderResponse> {
  return postJson<WorkOrderResponse>(`${base(id)}/appointment/cancel`, { reason })
}

/** The URL of one of a work order's job photos (office), for an <img> or a link. */
export function workOrderPhotoUrl(workOrderId: Id, photoId: Id): string {
  return `${base(workOrderId)}/photos/${encodeURIComponent(photoId)}`
}
