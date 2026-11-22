import { describe, expect, it } from 'vitest'
import type { ConflictingAppointment } from '../../api/client.ts'
import { describeConflict } from './conflicts.ts'
import { setTradeSelected, toggleSkill, tradeSelection } from './skills.ts'
import { toWorkingDayRows, toWorkingHoursRequest } from './workingHours.ts'

describe('describeConflict', () => {
  const conflict = (reason: ConflictingAppointment['reason']): ConflictingAppointment => ({
    appointmentId: 'a1',
    workOrderId: 'w1',
    workOrderReferenceNumber: 'WO-000001',
    startUtc: '2026-11-22T20:00:00Z',
    endUtc: '2026-11-22T21:00:00Z',
    reason,
  })

  it('gives the New Zealand date and time with the reason in plain words', () => {
    expect(describeConflict(conflict('SkillRemoved'))).toMatch(/^Mon.*23 Nov 2026, 9:00\s?am – 10:00\s?am · needs the skill being removed$/i)
  })

  it('explains each kind of conflict', () => {
    expect(describeConflict(conflict('OutsideNewWorkingHours'))).toContain('would be outside the new working hours')
    expect(describeConflict(conflict('OverlapsTimeOff'))).toContain('overlaps the time off')
    expect(describeConflict(conflict('TechnicianDeactivated'))).toContain('is booked with this technician')
  })
})

describe('working hours editor', () => {
  it('shows all seven days, Monday first, with days off switched off', () => {
    const rows = toWorkingDayRows([
      { dayOfWeek: 'Tuesday', startTime: '07:30:00', endTime: '15:30:00' },
      { dayOfWeek: 'Monday', startTime: '08:00:00', endTime: '17:00:00' },
    ])

    expect(rows.map((r) => r.dayOfWeek)).toEqual(['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'])
    expect(rows[1]).toEqual({ dayOfWeek: 'Tuesday', working: true, startTime: '07:30', endTime: '15:30' })
    expect(rows[2].working).toBe(false)
  })

  it('sends only working days', () => {
    const rows = toWorkingDayRows([{ dayOfWeek: 'Monday', startTime: '08:00:00', endTime: '17:00:00' }])

    expect(toWorkingHoursRequest(rows)).toEqual({ days: [{ dayOfWeek: 'Monday', startTime: '08:00', endTime: '17:00' }] })
  })

  it('reports working days that do not start before they end', () => {
    const rows = toWorkingDayRows([]).map((row) =>
      row.dayOfWeek === 'Friday' ? { ...row, working: true, startTime: '17:00', endTime: '09:00' } : row,
    )

    expect(toWorkingHoursRequest(rows)).toEqual({ errors: ['Friday: the start time must be before the end time.'] })
  })
})

describe('skills with a select-all-by-trade shortcut', () => {
  const plumbing = ['p1', 'p2', 'p3']

  it('knows whether all, some or none of a trade is selected', () => {
    expect(tradeSelection(new Set(), plumbing)).toBe('none')
    expect(tradeSelection(new Set(['p1']), plumbing)).toBe('some')
    expect(tradeSelection(new Set(plumbing), plumbing)).toBe('all')
  })

  it('selects or clears a whole trade without touching other trades', () => {
    const selected = setTradeSelected(new Set(['e1', 'p1']), plumbing, true)
    expect([...selected].sort()).toEqual(['e1', 'p1', 'p2', 'p3'])
    expect([...setTradeSelected(selected, plumbing, false)]).toEqual(['e1'])
  })

  it('toggles one skill', () => {
    expect([...toggleSkill(new Set(['p1']), 'p2')].sort()).toEqual(['p1', 'p2'])
    expect([...toggleSkill(new Set(['p1']), 'p1')]).toEqual([])
  })
})
