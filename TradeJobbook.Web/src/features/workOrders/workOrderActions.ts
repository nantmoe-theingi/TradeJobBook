import type { UnavailableReason, WorkOrderStatus } from '../../api/types.ts'

export interface WorkOrderActions {
  /** Change the job details (Draft only). */
  edit: boolean
  /** Book a technician: the first visit (Draft) or another visit (On hold). */
  schedule: boolean
  /** Move the scheduled visit to another time or technician (Scheduled). */
  reschedule: boolean
  /** Cancel the scheduled visit (Scheduled): back to Draft for a first visit, On hold for a later one. */
  cancelAppointment: boolean
  /** Cancel the appointment and edit straight away: only a first visit, as a job that has had a visit can't be edited. */
  cancelAndEdit: boolean
}

/**
 * Which actions the work order page offers, matching the API's rules. Nothing can be changed by the office while the
 * job is in progress (the technician uses "Needs another visit") or once it is completed.
 */
export function workOrderActions(status: WorkOrderStatus, hasEarlierVisits: boolean): WorkOrderActions {
  const scheduled = status === 'Scheduled'
  return {
    edit: status === 'Draft',
    schedule: status === 'Draft' || status === 'OnHold',
    reschedule: scheduled,
    cancelAppointment: scheduled,
    cancelAndEdit: scheduled && !hasEarlierVisits,
  }
}

/** A short explanation shown on the work order page when the status allows no office actions (or limits them). */
export function workOrderStatusNote(status: WorkOrderStatus): string | null {
  switch (status) {
    case 'InProgress':
      return 'The technician is working on this job. It can’t be changed until they complete it or mark it as needing another visit.'
    case 'OnHold':
      return 'This job needs another visit. Schedule it below; the job details can’t be edited after a visit.'
    case 'Completed':
      return 'This job is completed. Completed jobs are read-only.'
    default:
      return null
  }
}

export const workOrderStatusFilters: { label: string; status: WorkOrderStatus | null }[] = [
  { label: 'All', status: null },
  { label: 'Draft', status: 'Draft' },
  { label: 'Scheduled', status: 'Scheduled' },
  { label: 'In progress', status: 'InProgress' },
  { label: 'On hold', status: 'OnHold' },
  { label: 'Completed', status: 'Completed' },
]

const unavailableLabels: Record<UnavailableReason, string> = {
  Inactive: 'Inactive',
  NotQualified: 'Not qualified for this category',
  OutsideWorkingHours: 'Outside working hours',
  OnTimeOff: 'On time off',
  OverlappingAppointment: 'Already booked then',
}

/** "Not qualified for this category; Outside working hours". */
export function describeUnavailable(reasons: UnavailableReason[]): string {
  return reasons.map((reason) => unavailableLabels[reason] ?? reason).join('; ')
}
