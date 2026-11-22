import type { UnavailableReason, WorkOrderStatus } from '../../api/types.ts'

export interface WorkOrderActions {
  /** Change the job details (Draft only; a Scheduled work order must have its appointment cancelled first). */
  edit: boolean
  /** Book a technician (Draft). */
  schedule: boolean
  /** Move to another time or technician (Scheduled). */
  reschedule: boolean
  /** Cancel the appointment; the work order returns to Draft (Scheduled). */
  cancelAppointment: boolean
  /** Cancel the appointment and open the edit form straight away (Scheduled). */
  cancelAndEdit: boolean
}

/** Which actions the work order page offers for each status, matching the API's rules. */
export function workOrderActions(status: WorkOrderStatus): WorkOrderActions {
  const scheduled = status === 'Scheduled'
  return { edit: !scheduled, schedule: !scheduled, reschedule: scheduled, cancelAppointment: scheduled, cancelAndEdit: scheduled }
}

export const workOrderStatusFilters: { label: string; status: WorkOrderStatus | null }[] = [
  { label: 'All', status: null },
  { label: 'Draft', status: 'Draft' },
  { label: 'Scheduled', status: 'Scheduled' },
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
