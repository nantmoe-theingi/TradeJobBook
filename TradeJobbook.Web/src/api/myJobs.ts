import { apiRequest, deleteRequest, postForm, postJson, putJson } from './client.ts'
import type { DateOnlyString, Id, MyJobDetailsResponse, MyJobsResponse } from './types.ts'

const base = (appointmentId: Id) => `/api/me/appointments/${encodeURIComponent(appointmentId)}`

/** GET /api/me/appointments — the signed-in technician's visits; from today for two weeks when no period is given. */
export function listMyJobs(from: DateOnlyString | null, to: DateOnlyString | null, signal?: AbortSignal): Promise<MyJobsResponse> {
  const query = new URLSearchParams()
  if (from) query.set('from', from)
  if (to) query.set('to', to)
  const text = query.toString()
  return apiRequest<MyJobsResponse>(`/api/me/appointments${text ? `?${text}` : ''}`, { signal })
}

/** GET /api/me/appointments/{id} — one of the technician's own visits with its records (404 for anyone else's). */
export function getMyJob(appointmentId: Id, signal?: AbortSignal): Promise<MyJobDetailsResponse> {
  return apiRequest<MyJobDetailsResponse>(base(appointmentId), { signal })
}

// Every action below returns the visit as it now stands.

/** Scheduled → In progress, at or after the appointment's start time. */
export const startJob = (appointmentId: Id) => postJson<MyJobDetailsResponse>(`${base(appointmentId)}/start`, {})

/** Scheduled or In progress → On hold, with a reason; ends this visit. */
export const markNeedsAnotherVisit = (appointmentId: Id, reason: string) =>
  postJson<MyJobDetailsResponse>(`${base(appointmentId)}/needs-another-visit`, { reason })

/** In progress → Completed, with a summary (needs at least one labour entry). */
export const completeJob = (appointmentId: Id, summary: string) =>
  postJson<MyJobDetailsResponse>(`${base(appointmentId)}/complete`, { summary })

export interface LabourInput {
  /** ISO 8601 (UTC). */
  start: string
  end: string
  note: string | null
}

export const addLabour = (appointmentId: Id, input: LabourInput) => postJson<MyJobDetailsResponse>(`${base(appointmentId)}/labour`, input)

export const changeLabour = (appointmentId: Id, labourId: Id, input: LabourInput) =>
  putJson<MyJobDetailsResponse>(`${base(appointmentId)}/labour/${encodeURIComponent(labourId)}`, input)

export const deleteLabour = (appointmentId: Id, labourId: Id) =>
  deleteRequest<MyJobDetailsResponse>(`${base(appointmentId)}/labour/${encodeURIComponent(labourId)}`)

export interface MaterialInput {
  description: string
  quantity: number
  unit: string
}

export const addMaterial = (appointmentId: Id, input: MaterialInput) =>
  postJson<MyJobDetailsResponse>(`${base(appointmentId)}/materials`, input)

export const changeMaterial = (appointmentId: Id, materialId: Id, input: MaterialInput) =>
  putJson<MyJobDetailsResponse>(`${base(appointmentId)}/materials/${encodeURIComponent(materialId)}`, input)

export const deleteMaterial = (appointmentId: Id, materialId: Id) =>
  deleteRequest<MyJobDetailsResponse>(`${base(appointmentId)}/materials/${encodeURIComponent(materialId)}`)

/** Notes are append-only: there is no change or delete. */
export const addNote = (appointmentId: Id, text: string) => postJson<MyJobDetailsResponse>(`${base(appointmentId)}/notes`, { text })

/** Uploads 1–10 photos (JPEG, PNG or HEIC, up to 10 MB each) with an optional caption for each. */
export function uploadPhotos(appointmentId: Id, photos: File[], caption: string): Promise<MyJobDetailsResponse> {
  const form = new FormData()
  for (const photo of photos) form.append('photos', photo, photo.name)
  if (caption.trim()) form.append('caption', caption.trim())
  return postForm<MyJobDetailsResponse>(`${base(appointmentId)}/photos`, form)
}

export const changePhotoCaption = (appointmentId: Id, photoId: Id, caption: string) =>
  putJson<MyJobDetailsResponse>(`${base(appointmentId)}/photos/${encodeURIComponent(photoId)}`, { caption })

export const deletePhoto = (appointmentId: Id, photoId: Id) =>
  deleteRequest<MyJobDetailsResponse>(`${base(appointmentId)}/photos/${encodeURIComponent(photoId)}`)

/** The URL of one of the job's photos, for an <img> or a link (the session cookie is sent automatically). */
export const myJobPhotoUrl = (appointmentId: Id, photoId: Id) => `${base(appointmentId)}/photos/${encodeURIComponent(photoId)}`
