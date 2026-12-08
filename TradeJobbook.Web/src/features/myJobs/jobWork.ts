import type { LabourRecordResponse, MyJobResponse } from '../../api/types.ts'

/** What the technician can do on a visit right now (the API applies the same rules). */
export interface TechnicianJobActions {
  start: boolean
  needsAnotherVisit: boolean
  /** Add or change labour, materials, notes and photos. */
  record: boolean
  complete: boolean
  /** Before the appointment's start time, nothing can be done yet; this is when it can. */
  availableFrom: string | null
}

/**
 * Starting, and "needs another visit", are allowed from the appointment's start time. Recording and completing need the
 * job to be in progress. A completed visit is read-only.
 */
export function technicianJobActions(job: MyJobResponse, now: Date = new Date()): TechnicianJobActions {
  const current = job.appointmentStatus === 'Scheduled'
  const started = now.getTime() >= Date.parse(job.startUtc)
  const inProgress = current && job.workOrderStatus === 'InProgress'
  const scheduled = current && job.workOrderStatus === 'Scheduled'

  return {
    start: scheduled && started,
    needsAnotherVisit: (scheduled || inProgress) && started,
    record: inProgress,
    complete: inProgress,
    availableFrom: scheduled && !started ? job.startUtc : null,
  }
}

/** Total minutes of the given labour entries. */
export function totalLabourMinutes(labour: { startUtc: string; endUtc: string }[]): number {
  return Math.round(labour.reduce((sum, entry) => sum + (Date.parse(entry.endUtc) - Date.parse(entry.startUtc)), 0) / 60_000)
}

const MAX_LABOUR_MS = 12 * 60 * 60_000

/**
 * The labour entry offered when finishing a visit that has none yet: from the appointment's start time to now (to the
 * minute, at most 12 hours). Null if this visit already has labour, or it's not yet the start time. The technician
 * confirms or adjusts it; it is never saved without them.
 */
export function suggestedLabour(
  job: MyJobResponse,
  labour: LabourRecordResponse[],
  now: Date = new Date(),
): { startUtc: string; endUtc: string } | null {
  if (labour.some((entry) => entry.appointmentId === job.appointmentId)) {
    return null
  }

  const end = Math.floor(now.getTime() / 60_000) * 60_000
  const start = Math.max(Date.parse(job.startUtc), end - MAX_LABOUR_MS)
  return end > start ? { startUtc: new Date(start).toISOString(), endUtc: new Date(end).toISOString() } : null
}
