import { apiRequest, deleteRequest, postJson, putJson } from './client.ts'
import type {
  CreateTechnicianRequest,
  CreatedTechnicianResponse,
  Id,
  TechnicianResponse,
  TechnicianSummaryResponse,
  TimeOffResponse,
  WorkingHoursDayRequest,
} from './types.ts'

const base = (id: Id) => `/api/technicians/${encodeURIComponent(id)}`

/** GET /api/technicians — active and inactive, by name. */
export function listTechnicians(signal?: AbortSignal): Promise<TechnicianSummaryResponse[]> {
  return apiRequest<TechnicianSummaryResponse[]>('/api/technicians', { signal })
}

/** GET /api/technicians/{id} */
export function getTechnician(id: Id, signal?: AbortSignal): Promise<TechnicianResponse> {
  return apiRequest<TechnicianResponse>(base(id), { signal })
}

/** POST /api/technicians — the response holds the temporary password, shown once. */
export function createTechnician(request: CreateTechnicianRequest): Promise<CreatedTechnicianResponse> {
  return postJson<CreatedTechnicianResponse>('/api/technicians', request)
}

/** PUT /api/technicians/{id} — name and phone. */
export function updateTechnician(id: Id, displayName: string, phone: string | null): Promise<TechnicianResponse> {
  return putJson<TechnicianResponse>(base(id), { displayName, phone })
}

/** PUT /api/technicians/{id}/skills — 409 lists appointments that need a removed skill. */
export function setTechnicianSkills(id: Id, serviceCategoryIds: Id[]): Promise<TechnicianResponse> {
  return putJson<TechnicianResponse>(`${base(id)}/skills`, { serviceCategoryIds })
}

/** PUT /api/technicians/{id}/working-hours — 409 lists appointments outside the new hours. */
export function setTechnicianWorkingHours(id: Id, days: WorkingHoursDayRequest[]): Promise<TechnicianResponse> {
  return putJson<TechnicianResponse>(`${base(id)}/working-hours`, { days })
}

/** POST /api/technicians/{id}/time-off — times as ISO 8601; 409 lists overlapping appointments. */
export function addTimeOff(id: Id, start: string, end: string, reason: string): Promise<TimeOffResponse> {
  return postJson<TimeOffResponse>(`${base(id)}/time-off`, { start, end, reason })
}

/** DELETE /api/technicians/{id}/time-off/{timeOffId} */
export function removeTimeOff(id: Id, timeOffId: Id): Promise<void> {
  return deleteRequest<void>(`${base(id)}/time-off/${encodeURIComponent(timeOffId)}`)
}

/** POST /api/technicians/{id}/deactivate — 409 lists booked appointments that must be reassigned first. */
export function deactivateTechnician(id: Id): Promise<TechnicianResponse> {
  return postJson<TechnicianResponse>(`${base(id)}/deactivate`, {})
}

/** POST /api/technicians/{id}/reactivate */
export function reactivateTechnician(id: Id): Promise<TechnicianResponse> {
  return postJson<TechnicianResponse>(`${base(id)}/reactivate`, {})
}

/** POST /api/technicians/{id}/temporary-password — shown once; clears lockout and ends the technician's sessions. */
export async function issueTemporaryPassword(id: Id): Promise<string> {
  const response = await postJson<{ temporaryPassword: string }>(`${base(id)}/temporary-password`, {})
  return response.temporaryPassword
}
