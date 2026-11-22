import type { DayOfWeekName, WorkingHoursDayRequest, WorkingHoursResponse } from '../../api/types.ts'

export const weekdays: DayOfWeekName[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

/** One weekday in the working hours editor. Times are "HH:mm" in New Zealand time. */
export interface WorkingDayRow {
  dayOfWeek: DayOfWeekName
  working: boolean
  startTime: string
  endTime: string
}

/** All seven days, Monday first. Days off keep a sensible default time for when they are switched on. */
export function toWorkingDayRows(hours: WorkingHoursResponse[]): WorkingDayRow[] {
  return weekdays.map((dayOfWeek) => {
    const block = hours.find((h) => h.dayOfWeek === dayOfWeek)
    return block
      ? { dayOfWeek, working: true, startTime: block.startTime.slice(0, 5), endTime: block.endTime.slice(0, 5) }
      : { dayOfWeek, working: false, startTime: '08:00', endTime: '17:00' }
  })
}

/** The working days to send to the API, or the problems to fix first (each working day must start before it ends). */
export function toWorkingHoursRequest(rows: WorkingDayRow[]): { days: WorkingHoursDayRequest[] } | { errors: string[] } {
  const errors = rows
    .filter((row) => row.working && row.startTime >= row.endTime)
    .map((row) => `${row.dayOfWeek}: the start time must be before the end time.`)

  if (errors.length > 0) {
    return { errors }
  }

  return {
    days: rows
      .filter((row) => row.working)
      .map(({ dayOfWeek, startTime, endTime }) => ({ dayOfWeek, startTime, endTime })),
  }
}
