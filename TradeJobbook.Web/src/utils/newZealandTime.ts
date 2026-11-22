// Times are stored and sent by the API in UTC and shown in New Zealand time (CLAUDE.md). These helpers convert
// between the two without a date library, using the browser's built-in time zone data for Pacific/Auckland,
// so daylight saving is always handled correctly whatever time zone the browser itself is in.

const NEW_ZEALAND_TIME_ZONE = 'Pacific/Auckland'

interface WallClock {
  year: number
  month: number
  day: number
  hour: number
  minute: number
}

const wallClockFormat = new Intl.DateTimeFormat('en-NZ', {
  timeZone: NEW_ZEALAND_TIME_ZONE,
  year: 'numeric',
  month: 'numeric',
  day: 'numeric',
  hour: 'numeric',
  minute: 'numeric',
  hourCycle: 'h23',
})

function wallClockOf(instant: Date): WallClock {
  const parts = wallClockFormat.formatToParts(instant)
  const value = (type: Intl.DateTimeFormatPartTypes) => Number(parts.find((p) => p.type === type)?.value)

  return { year: value('year'), month: value('month'), day: value('day'), hour: value('hour'), minute: value('minute') }
}

const pad = (n: number) => String(n).padStart(2, '0')

/** The New Zealand date ("yyyy-MM-dd") of a UTC timestamp. */
export function nzDateOf(utc: string | Date): string {
  const clock = wallClockOf(new Date(utc))
  return `${clock.year}-${pad(clock.month)}-${pad(clock.day)}`
}

/** The New Zealand wall-clock time ("HH:mm", 24-hour) of a UTC timestamp. */
export function nzTimeOf(utc: string | Date): string {
  const clock = wallClockOf(new Date(utc))
  return `${pad(clock.hour)}:${pad(clock.minute)}`
}

/**
 * The UTC instant (ISO 8601, ending in "Z") of a New Zealand date and wall-clock time ("HH:mm"). A time skipped when
 * daylight saving starts moves forward an hour; a time that happens twice when it ends is taken as the first.
 */
export function nzWallClockToUtc(date: string, time: string): string {
  const [year, month, day] = date.split('-').map(Number)
  const [hour, minute] = time.split(':').map(Number)
  const asIfUtc = Date.UTC(year, month - 1, day, hour, minute)

  // New Zealand's offset at a given instant: its wall-clock reading minus the instant itself.
  const offsetAt = (instant: number) => {
    const clock = wallClockOf(new Date(instant))
    return Date.UTC(clock.year, clock.month - 1, clock.day, clock.hour, clock.minute) - instant
  }

  // The real instant is 12–13 hours before the reading taken as UTC. Try the offsets in force a little before and
  // after it (they differ only near a daylight-saving change), preferring the larger (daylight time) so an
  // ambiguous time is its first occurrence.
  const candidates = [offsetAt(asIfUtc - 25 * 3_600_000), offsetAt(asIfUtc)]
    .sort((a, b) => b - a)
    .map((offset) => asIfUtc - offset)
  const exact = candidates.find((instant) => nzDateOf(new Date(instant)) === date && nzTimeOf(new Date(instant)) === time)

  // No exact match means the time was skipped at the start of daylight saving: use the same reading an hour later.
  const instant = exact ?? Math.min(...candidates) + 3_600_000
  return new Date(instant).toISOString().replace('.000Z', 'Z')
}

const timeFormat = new Intl.DateTimeFormat('en-NZ', {
  timeZone: NEW_ZEALAND_TIME_ZONE,
  hour: 'numeric',
  minute: '2-digit',
  hour12: true,
})

const dateFormat = new Intl.DateTimeFormat('en-NZ', {
  timeZone: NEW_ZEALAND_TIME_ZONE,
  weekday: 'short',
  day: 'numeric',
  month: 'short',
  year: 'numeric',
})

/** "9:00 am" in New Zealand time. */
export function formatNzTime(utc: string | Date): string {
  return timeFormat.format(new Date(utc))
}

/** "Mon, 23 Nov 2026" in New Zealand time. */
export function formatNzDate(utc: string | Date): string {
  return dateFormat.format(new Date(utc))
}

/** "Mon, 23 Nov 2026, 9:00 am" in New Zealand time. */
export function formatNzDateTime(utc: string | Date): string {
  return `${formatNzDate(utc)}, ${formatNzTime(utc)}`
}

/** "9:00 am – 10:30 am" in New Zealand time. */
export function formatNzTimeRange(startUtc: string, endUtc: string): string {
  return `${formatNzTime(startUtc)} – ${formatNzTime(endUtc)}`
}

/** "8:00 am" for a wall-clock time of day such as "08:00:00" or "08:00" (already New Zealand time). */
export function formatTimeOfDay(time: string): string {
  const [hour, minute] = time.split(':').map(Number)
  const suffix = hour < 12 ? 'am' : 'pm'
  return `${hour % 12 === 0 ? 12 : hour % 12}:${pad(minute)} ${suffix}`
}

/** "45 min", "1 h", "2 h 30 min". */
export function formatDuration(minutes: number): string {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest} min`
  return rest === 0 ? `${hours} h` : `${hours} h ${rest} min`
}

/** Adds days to a "yyyy-MM-dd" date. */
export function addDays(date: string, days: number): string {
  const [year, month, day] = date.split('-').map(Number)
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10)
}

/** The weekday name of a "yyyy-MM-dd" date, e.g. "Monday". */
export function weekdayOf(date: string): 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday' {
  const [year, month, day] = date.split('-').map(Number)
  const names = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'] as const
  return names[new Date(Date.UTC(year, month - 1, day)).getUTCDay()]
}

/** The Monday on or before a "yyyy-MM-dd" date. */
export function mondayOf(date: string): string {
  const [year, month, day] = date.split('-').map(Number)
  const weekday = new Date(Date.UTC(year, month - 1, day)).getUTCDay()
  return addDays(date, -((weekday + 6) % 7))
}

/** Appointment slots and working hours use 15-minute steps (CLAUDE.md). */
export const SLOT_MINUTES = 15
export const MIN_DURATION_MINUTES = 15
export const MAX_DURATION_MINUTES = 600

/** "00:00", "00:15", … "23:45". */
export function quarterHourTimes(): string[] {
  return Array.from({ length: (24 * 60) / SLOT_MINUTES }, (_, i) => {
    const minutes = i * SLOT_MINUTES
    return `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`
  })
}

/** 15, 30, … 600. */
export function durationOptions(): number[] {
  return Array.from({ length: MAX_DURATION_MINUTES / SLOT_MINUTES }, (_, i) => (i + 1) * SLOT_MINUTES)
}

/** "Mon 23 Nov" for a "yyyy-MM-dd" date, exactly as given (no time zone shift). */
export function formatDateOnlyShort(date: string): string {
  const [year, month, day] = date.split('-').map(Number)
  return new Intl.DateTimeFormat('en-NZ', { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' })
    .format(new Date(Date.UTC(year, month - 1, day)))
    .replace(',', '')
}
