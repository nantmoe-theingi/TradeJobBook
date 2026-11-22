import { apiRequest } from './client.ts'
import type { DateOnlyString, Id, MyJobResponse, MyJobsResponse } from './types.ts'

/** GET /api/me/appointments — the signed-in technician's jobs; from today for two weeks when no period is given. */
export function listMyJobs(from: DateOnlyString | null, to: DateOnlyString | null, signal?: AbortSignal): Promise<MyJobsResponse> {
  const query = new URLSearchParams()
  if (from) query.set('from', from)
  if (to) query.set('to', to)
  const text = query.toString()
  return apiRequest<MyJobsResponse>(`/api/me/appointments${text ? `?${text}` : ''}`, { signal })
}

/** GET /api/me/appointments/{id} — one of the technician's own jobs (404 for anyone else's). */
export function getMyJob(appointmentId: Id, signal?: AbortSignal): Promise<MyJobResponse> {
  return apiRequest<MyJobResponse>(`/api/me/appointments/${encodeURIComponent(appointmentId)}`, { signal })
}
