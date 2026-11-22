import type { ConflictingAppointment } from '../../api/client.ts'
import { formatNzDate, formatNzTimeRange } from '../../utils/newZealandTime.ts'

const reasonLabels: Record<ConflictingAppointment['reason'], string> = {
  SkillRemoved: 'needs the skill being removed',
  OutsideNewWorkingHours: 'would be outside the new working hours',
  OverlapsTimeOff: 'overlaps the time off',
  TechnicianDeactivated: 'is booked with this technician',
}

/** "Mon, 23 Nov 2026, 9:00 am – 10:00 am · needs the skill being removed" (the reference is shown as a link). */
export function describeConflict(conflict: ConflictingAppointment): string {
  return `${formatNzDate(conflict.startUtc)}, ${formatNzTimeRange(conflict.startUtc, conflict.endUtc)} · ${reasonLabels[conflict.reason] ?? conflict.reason}`
}
