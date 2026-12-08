import { describe, expect, it } from 'vitest'
import { nextRequestStep } from '../requests/requestStatus.ts'
import { describeUnavailable, workOrderActions, workOrderStatusNote } from './workOrderActions.ts'

describe('workOrderActions', () => {
  const none = { edit: false, schedule: false, reschedule: false, cancelAppointment: false, cancelAndEdit: false }

  it('lets a Draft work order be edited and scheduled', () => {
    expect(workOrderActions('Draft', false)).toEqual({ ...none, edit: true, schedule: true })
  })

  it('offers a first scheduled visit rescheduling, cancelling, and cancelling to edit', () => {
    expect(workOrderActions('Scheduled', false)).toEqual({ ...none, reschedule: true, cancelAppointment: true, cancelAndEdit: true })
  })

  it('does not offer cancel-and-edit on a later visit, because a job that has had a visit can’t be edited', () => {
    expect(workOrderActions('Scheduled', true)).toEqual({ ...none, reschedule: true, cancelAppointment: true })
  })

  it('offers only scheduling another visit for an On hold job', () => {
    expect(workOrderActions('OnHold', true)).toEqual({ ...none, schedule: true })
  })

  it('offers nothing while In progress or once Completed', () => {
    expect(workOrderActions('InProgress', false)).toEqual(none)
    expect(workOrderActions('Completed', true)).toEqual(none)
  })

  it('explains the statuses that limit what the office can do', () => {
    expect(workOrderStatusNote('InProgress')).toMatch(/technician is working/)
    expect(workOrderStatusNote('OnHold')).toMatch(/needs another visit/)
    expect(workOrderStatusNote('Completed')).toMatch(/read-only/)
    expect(workOrderStatusNote('Draft')).toBeNull()
  })
})

describe('describeUnavailable', () => {
  it('explains every reason in plain words', () => {
    expect(describeUnavailable(['NotQualified', 'OutsideWorkingHours', 'OnTimeOff', 'OverlappingAppointment', 'Inactive'])).toBe(
      'Not qualified for this category; Outside working hours; On time off; Already booked then; Inactive',
    )
    expect(describeUnavailable([])).toBe('')
  })
})

describe('nextRequestStep', () => {
  it('follows New → review, Reviewed → convert, Converted → open the work order', () => {
    expect(nextRequestStep('New')).toBe('review')
    expect(nextRequestStep('Reviewed')).toBe('convert')
    expect(nextRequestStep('Converted')).toBe('openWorkOrder')
  })
})
