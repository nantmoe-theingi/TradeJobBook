import { describe, expect, it } from 'vitest'
import { formatDateOnly, newZealandToday } from './newZealandDate.ts'

describe('newZealandToday', () => {
  it('is still the same date just before midnight in Auckland (daylight time, UTC+13)', () => {
    expect(newZealandToday(new Date('2026-11-20T10:59:00Z'))).toBe('2026-11-20')
  })

  it('moves to the next date after midnight in Auckland, even though it is the same date in UTC', () => {
    // 11:30 UTC on 20 November is 00:30 on 21 November in Auckland.
    expect(newZealandToday(new Date('2026-11-20T11:30:00Z'))).toBe('2026-11-21')
  })

  it('uses the standard-time offset (UTC+12) in winter', () => {
    expect(newZealandToday(new Date('2026-07-01T11:59:00Z'))).toBe('2026-07-01')
    expect(newZealandToday(new Date('2026-07-01T12:30:00Z'))).toBe('2026-07-02')
  })

  it('returns a yyyy-MM-dd string for the current time by default', () => {
    expect(newZealandToday()).toMatch(/^\d{4}-\d{2}-\d{2}$/)
  })
})

describe('formatDateOnly', () => {
  it('shows the weekday, day, month, and year', () => {
    const formatted = formatDateOnly('2026-11-20')

    expect(formatted).toContain('Fri')
    expect(formatted).toContain('20 Nov 2026')
  })

  it('shows the date exactly as given, without a time zone shift', () => {
    expect(formatDateOnly('2026-01-01')).toContain('1 Jan 2026')
    expect(formatDateOnly('2026-12-31')).toContain('31 Dec 2026')
  })
})
