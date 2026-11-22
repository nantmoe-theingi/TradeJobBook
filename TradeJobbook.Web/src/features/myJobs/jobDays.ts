import type { MyJobResponse } from '../../api/types.ts'
import { formatDateOnly } from '../../utils/newZealandDate.ts'
import { addDays, nzDateOf } from '../../utils/newZealandTime.ts'

export interface JobDay {
  date: string
  /** "Today", "Tomorrow", or "Wed, 25 Nov 2026". */
  label: string
  jobs: MyJobResponse[]
}

/** Groups jobs by the New Zealand day they start, in date order, earliest job first within each day. */
export function groupJobsByDay(jobs: MyJobResponse[], today: string): JobDay[] {
  const days = new Map<string, MyJobResponse[]>()
  for (const job of [...jobs].sort((a, b) => Date.parse(a.startUtc) - Date.parse(b.startUtc))) {
    const date = nzDateOf(job.startUtc)
    days.set(date, [...(days.get(date) ?? []), job])
  }

  return [...days.entries()]
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([date, dayJobs]) => ({ date, label: dayLabel(date, today), jobs: dayJobs }))
}

/** "Today", "Tomorrow", or the date. */
export function dayLabel(date: string, today: string): string {
  if (date === today) return 'Today'
  if (date === addDays(today, 1)) return 'Tomorrow'
  return formatDateOnly(date)
}

/** A phone number as a tel: link target ("021 555 1234" → "tel:0215551234"). */
export function telHref(phone: string): string {
  return `tel:${phone.replace(/[^0-9+]/g, '')}`
}
