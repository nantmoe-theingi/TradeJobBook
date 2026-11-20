const NEW_ZEALAND_TIME_ZONE = 'Pacific/Auckland'

/**
 * Today's date in New Zealand as "yyyy-MM-dd" (the format of <input type="date"> and the API).
 * Uses New Zealand time rather than the browser's own time zone, matching the backend rule that a
 * preferred service date cannot be in the past "according to the New Zealand date".
 */
export function newZealandToday(now: Date = new Date()): string {
  const parts = new Intl.DateTimeFormat('en-NZ', {
    timeZone: NEW_ZEALAND_TIME_ZONE,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(now)

  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? ''

  return `${part('year')}-${part('month')}-${part('day')}`
}

/** "Fri, 20 Nov 2026" for a "yyyy-MM-dd" date, shown exactly as entered (no time zone shift). */
export function formatDateOnly(date: string): string {
  const [year, month, day] = date.split('-').map(Number)

  return new Intl.DateTimeFormat('en-NZ', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(Date.UTC(year, month - 1, day)))
}
