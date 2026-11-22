import { describe, expect, it } from 'vitest'
import {
  addDays,
  durationOptions,
  formatDateOnlyShort,
  formatDuration,
  formatNzDateTime,
  formatNzTimeRange,
  formatTimeOfDay,
  mondayOf,
  nzDateOf,
  nzTimeOf,
  nzWallClockToUtc,
  quarterHourTimes,
  weekdayOf,
} from './newZealandTime.ts'

describe('nzWallClockToUtc', () => {
  it('converts New Zealand daylight time (UTC+13)', () => {
    expect(nzWallClockToUtc('2026-11-23', '09:00')).toBe('2026-11-22T20:00:00Z')
  })

  it('converts New Zealand standard time (UTC+12)', () => {
    expect(nzWallClockToUtc('2026-07-06', '09:00')).toBe('2026-07-05T21:00:00Z')
  })

  it('handles the day daylight saving starts (26 September 2027)', () => {
    expect(nzWallClockToUtc('2027-09-26', '01:00')).toBe('2027-09-25T13:00:00Z') // still NZST
    expect(nzWallClockToUtc('2027-09-26', '04:00')).toBe('2027-09-25T15:00:00Z') // now NZDT
    // 02:30 doesn't exist that night; it moves forward to 03:30 NZDT.
    expect(nzWallClockToUtc('2027-09-26', '02:30')).toBe('2027-09-25T14:30:00Z')
  })

  it('takes the first (daylight) occurrence of a time repeated when daylight saving ends (4 April 2027)', () => {
    expect(nzWallClockToUtc('2027-04-04', '02:30')).toBe('2027-04-03T13:30:00Z')
  })

  it('converts midnight', () => {
    expect(nzWallClockToUtc('2026-11-23', '00:00')).toBe('2026-11-22T11:00:00Z')
  })
})

describe('reading UTC timestamps in New Zealand time', () => {
  it('gives the New Zealand date and time, which can be the next day', () => {
    expect(nzDateOf('2026-11-22T20:00:00Z')).toBe('2026-11-23')
    expect(nzTimeOf('2026-11-22T20:00:00Z')).toBe('09:00')
  })

  it('round-trips with nzWallClockToUtc', () => {
    const utc = nzWallClockToUtc('2027-09-27', '16:45')
    expect([nzDateOf(utc), nzTimeOf(utc)]).toEqual(['2027-09-27', '16:45'])
  })

  it('formats dates, times and ranges for display', () => {
    expect(formatNzDateTime('2026-11-22T20:00:00Z')).toMatch(/Mon.*23 Nov.*2026.*9:00\s?am/i)
    expect(formatNzTimeRange('2026-11-22T20:00:00Z', '2026-11-22T21:30:00Z')).toMatch(/9:00\s?am – 10:30\s?am/i)
  })
})

describe('date arithmetic on "yyyy-MM-dd" dates', () => {
  it('adds days across months and years', () => {
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02')
    expect(addDays('2026-11-23', -1)).toBe('2026-11-22')
  })

  it('formats a date for column headings without shifting it', () => {
    expect(formatDateOnlyShort('2026-11-23')).toBe('Mon 23 Nov')
  })

  it('finds the weekday and the Monday of the week', () => {
    expect(weekdayOf('2026-11-23')).toBe('Monday')
    expect(weekdayOf('2026-11-29')).toBe('Sunday')
    expect(mondayOf('2026-11-29')).toBe('2026-11-23')
    expect(mondayOf('2026-11-23')).toBe('2026-11-23')
    expect(mondayOf('2027-01-01')).toBe('2026-12-28')
  })
})

describe('time and duration choices', () => {
  it('offers every quarter hour of the day', () => {
    const times = quarterHourTimes()
    expect(times).toHaveLength(96)
    expect([times[0], times[37], times[95]]).toEqual(['00:00', '09:15', '23:45'])
  })

  it('offers durations of 15 to 600 minutes in 15-minute steps', () => {
    const options = durationOptions()
    expect([options[0], options[3], options.at(-1), options.length]).toEqual([15, 60, 600, 40])
  })

  it('formats times of day and durations', () => {
    expect(formatTimeOfDay('08:00:00')).toBe('8:00 am')
    expect(formatTimeOfDay('12:30')).toBe('12:30 pm')
    expect(formatTimeOfDay('00:15')).toBe('12:15 am')
    expect(formatTimeOfDay('17:00:00')).toBe('5:00 pm')
    expect([formatDuration(45), formatDuration(60), formatDuration(150)]).toEqual(['45 min', '1 h', '2 h 30 min'])
  })
})
