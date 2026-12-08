import { describe, expect, it } from 'vitest'
import type { CalendarAppointmentResponse, TechnicianWeekResponse, WeekScheduleResponse } from '../../api/types.ts'
import { buildWeekRows, calendarAppointmentState } from './weekGrid.ts'

const days = ['2026-11-23', '2026-11-24', '2026-11-25', '2026-11-26', '2026-11-27', '2026-11-28', '2026-11-29']

function appointment(id: string, startUtc: string, endUtc: string): CalendarAppointmentResponse {
  return {
    appointmentId: id,
    workOrderId: `wo-${id}`,
    workOrderReferenceNumber: `WO-${id}`,
    title: 'Blocked sink',
    priority: 'High',
    serviceCategoryName: 'Blocked drain',
    customerName: 'Jane Smith',
    propertyAddress: '22 Queen Street, Auckland',
    startUtc,
    endUtc,
    appointmentStatus: 'Scheduled',
    outcome: null,
    workOrderStatus: 'Scheduled',
  }
}

function technician(overrides: Partial<TechnicianWeekResponse> = {}): TechnicianWeekResponse {
  return {
    technicianId: 't1',
    displayName: 'Zoe',
    isActive: true,
    workingHours: ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'].map((dayOfWeek) => ({
      dayOfWeek: dayOfWeek as TechnicianWeekResponse['workingHours'][number]['dayOfWeek'],
      startTime: '08:00:00',
      endTime: '17:00:00',
    })),
    timeOff: [],
    appointments: [],
    ...overrides,
  }
}

const week = (technicians: TechnicianWeekResponse[]): WeekScheduleResponse => ({
  weekStart: days[0],
  startUtc: '2026-11-22T11:00:00Z',
  endUtc: '2026-11-29T11:00:00Z',
  days,
  technicians,
})

describe('buildWeekRows', () => {
  it('makes one row per technician and one cell per day, Monday first', () => {
    const rows = buildWeekRows(week([technician(), technician({ technicianId: 't2', displayName: 'Ana' })]))

    expect(rows).toHaveLength(2)
    expect(rows[0].cells.map((c) => c.date)).toEqual(days)
  })

  it('shows working hours on working days and nothing on days off', () => {
    const cells = buildWeekRows(week([technician()]))[0].cells

    expect(cells[0].workingHours).toBe('8:00 am – 5:00 pm')
    expect(cells[5].workingHours).toBeNull() // Saturday
  })

  it('puts each appointment on its New Zealand day, even when the UTC date is the day before', () => {
    // 09:00 NZDT on Monday 23 November is 20:00 UTC on Sunday 22 November.
    const later = appointment('2', '2026-11-23T01:00:00Z', '2026-11-23T02:00:00Z') // 14:00 Monday
    const earlier = appointment('1', '2026-11-22T20:00:00Z', '2026-11-22T21:00:00Z') // 09:00 Monday
    const tuesday = appointment('3', '2026-11-23T20:00:00Z', '2026-11-23T21:00:00Z')

    const cells = buildWeekRows(week([technician({ appointments: [later, tuesday, earlier] })]))[0].cells

    expect(cells[0].appointments.map((a) => a.appointmentId)).toEqual(['1', '2'])
    expect(cells[1].appointments.map((a) => a.appointmentId)).toEqual(['3'])
    expect(cells[2].appointments).toEqual([])
  })

  it('shows time off on every day it covers, with partial days described', () => {
    // From 13:00 Tuesday to 11:00 Thursday, New Zealand time.
    const cells = buildWeekRows(
      week([technician({ timeOff: [{ id: 'o1', startUtc: '2026-11-24T00:00:00Z', endUtc: '2026-11-25T22:00:00Z' }] })]),
    )[0].cells

    expect(cells[0].timeOff).toEqual([])
    expect(cells[1].timeOff[0]).toMatch(/^From 1:00\s?pm$/i)
    expect(cells[2].timeOff).toEqual(['All day'])
    expect(cells[3].timeOff[0]).toMatch(/^Until 11:00\s?am$/i)
    expect(cells[4].timeOff).toEqual([])
  })

  it('describes time off within a single day by its times', () => {
    // 10:00–12:00 Friday, New Zealand time.
    const cells = buildWeekRows(
      week([technician({ timeOff: [{ id: 'o1', startUtc: '2026-11-26T21:00:00Z', endUtc: '2026-11-26T23:00:00Z' }] })]),
    )[0].cells

    expect(cells[4].timeOff[0]).toMatch(/^10:00\s?am – 12:00\s?pm$/i)
  })
})

describe('calendarAppointmentState', () => {
  it('shows bookings still to do without a label', () => {
    expect(calendarAppointmentState({ appointmentStatus: 'Scheduled', outcome: null, workOrderStatus: 'Scheduled' })).toEqual({ kind: 'scheduled', label: null })
  })

  it('marks a started booking as in progress', () => {
    expect(calendarAppointmentState({ appointmentStatus: 'Scheduled', outcome: null, workOrderStatus: 'InProgress' })).toEqual({
      kind: 'in-progress',
      label: 'In progress',
    })
  })

  it('marks completed visits as done or needing another visit, whatever happened to the job later', () => {
    expect(calendarAppointmentState({ appointmentStatus: 'Completed', outcome: 'JobCompleted', workOrderStatus: 'Completed' })).toEqual({ kind: 'done', label: 'Done' })
    expect(calendarAppointmentState({ appointmentStatus: 'Completed', outcome: 'NeedsAnotherVisit', workOrderStatus: 'Scheduled' })).toEqual({
      kind: 'needs-visit',
      label: 'Needs another visit',
    })
  })
})
