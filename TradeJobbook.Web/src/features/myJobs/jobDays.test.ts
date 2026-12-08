import { describe, expect, it } from 'vitest'
import type { MyJobResponse } from '../../api/types.ts'
import { dayLabel, groupJobsByDay, telHref } from './jobDays.ts'

function job(id: string, startUtc: string): MyJobResponse {
  return {
    appointmentId: id,
    workOrderReferenceNumber: `WO-${id}`,
    startUtc,
    endUtc: startUtc,
    title: 'Blocked sink',
    description: 'Kitchen sink is blocked',
    priority: 'High',
    tradeTypeName: 'Plumbing',
    serviceCategoryName: 'Blocked drain',
    customerName: 'Jane Smith',
    customerPhone: '021 555 1234',
    propertyAddress: '22 Queen Street, Auckland',
    accessNotes: null,
    appointmentStatus: 'Scheduled',
    outcome: null,
    outcomeReason: null,
    workOrderStatus: 'Scheduled',
    completionSummary: null,
  }
}

describe('groupJobsByDay', () => {
  it('groups by New Zealand day in date order, earliest job first', () => {
    // 09:00 NZDT on Monday 23 November is 20:00 UTC on Sunday 22 November.
    const days = groupJobsByDay(
      [
        job('3', '2026-11-24T21:00:00Z'), // Wednesday 10:00
        job('2', '2026-11-23T01:00:00Z'), // Monday 14:00
        job('1', '2026-11-22T20:00:00Z'), // Monday 09:00
      ],
      '2026-11-23',
    )

    expect(days.map((d) => d.date)).toEqual(['2026-11-23', '2026-11-25'])
    expect(days[0].label).toBe('Today')
    expect(days[0].jobs.map((j) => j.appointmentId)).toEqual(['1', '2'])
    expect(days[1].jobs.map((j) => j.appointmentId)).toEqual(['3'])
  })

  it('returns no days when there are no jobs', () => {
    expect(groupJobsByDay([], '2026-11-23')).toEqual([])
  })
})

describe('dayLabel', () => {
  it('says Today and Tomorrow, otherwise the date', () => {
    expect(dayLabel('2026-11-23', '2026-11-23')).toBe('Today')
    expect(dayLabel('2026-11-24', '2026-11-23')).toBe('Tomorrow')
    expect(dayLabel('2026-11-25', '2026-11-23')).toMatch(/Wed.*25 Nov.*2026/)
  })
})

describe('telHref', () => {
  it('keeps only digits and a leading plus', () => {
    expect(telHref('021 555 1234')).toBe('tel:0215551234')
    expect(telHref('+64 (9) 555-0000')).toBe('tel:+6495550000')
  })
})
