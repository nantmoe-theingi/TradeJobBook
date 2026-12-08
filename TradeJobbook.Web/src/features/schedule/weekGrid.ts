import type { CalendarAppointmentResponse, TechnicianWeekResponse, WeekScheduleResponse } from '../../api/types.ts'
import { addDays, formatTimeOfDay, formatNzTime, nzDateOf, nzWallClockToUtc, weekdayOf } from '../../utils/newZealandTime.ts'

/** One cell of the weekly calendar: one technician on one New Zealand day. */
export interface DayCell {
  date: string
  /** "8:00 am – 5:00 pm", or null on a day off. */
  workingHours: string | null
  /** "All day", "From 1:00 pm", "Until 11:00 am" or "1:00 pm – 3:00 pm"; empty when not on time off. */
  timeOff: string[]
  /** Appointments starting that day, earliest first. */
  appointments: CalendarAppointmentResponse[]
}

export interface WeekRow {
  technician: TechnicianWeekResponse
  cells: DayCell[]
}

/**
 * Arranges the week into the calendar grid: one row per technician, one cell per day (Monday first), in New Zealand
 * time. An appointment belongs to the day it starts (appointments never cross midnight); time off can span several
 * days and is shown on each day it covers.
 */
export function buildWeekRows(week: WeekScheduleResponse): WeekRow[] {
  return week.technicians.map((technician) => ({
    technician,
    cells: week.days.map((date) => buildCell(technician, date)),
  }))
}

function buildCell(technician: TechnicianWeekResponse, date: string): DayCell {
  const hours = technician.workingHours.find((h) => h.dayOfWeek === weekdayOf(date))
  const dayStart = Date.parse(nzWallClockToUtc(date, '00:00'))
  const dayEnd = Date.parse(nzWallClockToUtc(addDays(date, 1), '00:00'))

  const timeOff = technician.timeOff
    .filter((t) => Date.parse(t.startUtc) < dayEnd && dayStart < Date.parse(t.endUtc))
    .map((t) => {
      const startsBefore = Date.parse(t.startUtc) <= dayStart
      const endsAfter = Date.parse(t.endUtc) >= dayEnd
      if (startsBefore && endsAfter) return 'All day'
      if (startsBefore) return `Until ${formatNzTime(t.endUtc)}`
      if (endsAfter) return `From ${formatNzTime(t.startUtc)}`
      return `${formatNzTime(t.startUtc)} – ${formatNzTime(t.endUtc)}`
    })

  return {
    date,
    workingHours: hours ? `${formatTimeOfDay(hours.startTime)} – ${formatTimeOfDay(hours.endTime)}` : null,
    timeOff,
    appointments: technician.appointments
      .filter((a) => nzDateOf(a.startUtc) === date)
      .sort((a, b) => Date.parse(a.startUtc) - Date.parse(b.startUtc)),
  }
}

/**
 * How a calendar booking is shown: still to do, in progress (started but not finished), done, or needing another
 * visit. The label is shown as text too, so colour is never the only signal.
 */
export function calendarAppointmentState(
  appointment: Pick<CalendarAppointmentResponse, 'appointmentStatus' | 'outcome' | 'workOrderStatus'>,
): { kind: 'scheduled' | 'in-progress' | 'done' | 'needs-visit'; label: string | null } {
  if (appointment.appointmentStatus === 'Completed') {
    return appointment.outcome === 'NeedsAnotherVisit'
      ? { kind: 'needs-visit', label: 'Needs another visit' }
      : { kind: 'done', label: 'Done' }
  }
  return appointment.workOrderStatus === 'InProgress' ? { kind: 'in-progress', label: 'In progress' } : { kind: 'scheduled', label: null }
}
