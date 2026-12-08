import { describe, expect, it } from 'vitest'
import type { LabourRecordResponse, MyJobResponse } from '../../api/types.ts'
import { statusLabel } from '../../components/statusLabels.ts'
import { suggestedLabour, technicianJobActions, totalLabourMinutes } from './jobWork.ts'

// 09:00–10:00 NZDT on Monday 23 November 2026.
const START = '2026-11-22T20:00:00.000Z'

function job(overrides: Partial<MyJobResponse> = {}): MyJobResponse {
  return {
    appointmentId: 'a1',
    workOrderReferenceNumber: 'WO-000001',
    startUtc: START,
    endUtc: '2026-11-22T21:00:00.000Z',
    title: 'Blocked sink',
    description: 'Kitchen sink',
    priority: 'High',
    tradeTypeName: 'Plumbing',
    serviceCategoryName: 'Blocked drain',
    customerName: 'Jane Smith',
    customerPhone: null,
    propertyAddress: '22 Queen Street',
    accessNotes: null,
    appointmentStatus: 'Scheduled',
    outcome: null,
    outcomeReason: null,
    workOrderStatus: 'Scheduled',
    completionSummary: null,
    ...overrides,
  }
}

const at = (iso: string) => new Date(iso)
const labour = (appointmentId: string, startUtc: string, endUtc: string): LabourRecordResponse => ({
  id: `l-${startUtc}`,
  appointmentId,
  startUtc,
  endUtc,
  note: null,
  recordedByName: 'Zoe',
  createdAtUtc: endUtc,
  isOwn: true,
})

describe('technicianJobActions', () => {
  it('offers nothing before the appointment starts, and says when it can start', () => {
    expect(technicianJobActions(job(), at('2026-11-22T19:59:00Z'))).toEqual({
      start: false,
      needsAnotherVisit: false,
      record: false,
      complete: false,
      availableFrom: START,
    })
  })

  it('offers Start and Needs another visit from the start time', () => {
    expect(technicianJobActions(job(), at(START))).toEqual({
      start: true,
      needsAnotherVisit: true,
      record: false,
      complete: false,
      availableFrom: null,
    })
  })

  it('offers recording, completing and Needs another visit while in progress', () => {
    expect(technicianJobActions(job({ workOrderStatus: 'InProgress' }), at('2026-11-22T20:30:00Z'))).toEqual({
      start: false,
      needsAnotherVisit: true,
      record: true,
      complete: true,
      availableFrom: null,
    })
  })

  it('makes a completed visit read-only, however it ended', () => {
    const none = { start: false, needsAnotherVisit: false, record: false, complete: false, availableFrom: null }
    expect(technicianJobActions(job({ appointmentStatus: 'Completed', workOrderStatus: 'Completed', outcome: 'JobCompleted' }), at(START))).toEqual(none)
    expect(technicianJobActions(job({ appointmentStatus: 'Completed', workOrderStatus: 'OnHold', outcome: 'NeedsAnotherVisit' }), at(START))).toEqual(none)
  })
})

describe('labour', () => {
  it('totals minutes across entries', () => {
    expect(totalLabourMinutes([labour('a1', START, '2026-11-22T20:30:00Z'), labour('a0', '2026-11-21T20:00:00Z', '2026-11-21T20:45:00Z')])).toBe(75)
    expect(totalLabourMinutes([])).toBe(0)
  })

  it('suggests the appointment start to now, to the minute, when this visit has no labour', () => {
    expect(suggestedLabour(job(), [], at('2026-11-22T20:47:30Z'))).toEqual({
      startUtc: START,
      endUtc: '2026-11-22T20:47:00.000Z',
    })
  })

  it('still suggests when only an earlier visit has labour, but not once this visit has some', () => {
    expect(suggestedLabour(job(), [labour('earlier-visit', '2026-11-21T20:00:00Z', '2026-11-21T21:00:00Z')], at('2026-11-22T20:30:00Z'))).not.toBeNull()
    expect(suggestedLabour(job(), [labour('a1', START, '2026-11-22T20:10:00Z')], at('2026-11-22T20:30:00Z'))).toBeNull()
  })

  it('suggests at most 12 hours, and nothing before the start time', () => {
    const suggestion = suggestedLabour(job(), [], at('2026-11-23T10:00:00Z'))!
    expect(Date.parse(suggestion.endUtc) - Date.parse(suggestion.startUtc)).toBe(12 * 60 * 60_000)
    expect(suggestedLabour(job(), [], at('2026-11-22T19:00:00Z'))).toBeNull()
  })
})

describe('statusLabel', () => {
  it('turns API values into readable words', () => {
    expect([statusLabel('InProgress'), statusLabel('OnHold'), statusLabel('NeedsAnotherVisit'), statusLabel('JobCompleted'), statusLabel('Draft')]).toEqual([
      'In progress',
      'On hold',
      'Needs another visit',
      'Job completed',
      'Draft',
    ])
  })
})
