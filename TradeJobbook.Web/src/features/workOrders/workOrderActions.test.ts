import { describe, expect, it } from 'vitest'
import { nextRequestStep } from '../requests/requestStatus.ts'
import { describeUnavailable, workOrderActions } from './workOrderActions.ts'

describe('workOrderActions', () => {
  it('lets a Draft work order be edited and scheduled, but not rescheduled or cancelled', () => {
    expect(workOrderActions('Draft')).toEqual({
      edit: true,
      schedule: true,
      reschedule: false,
      cancelAppointment: false,
      cancelAndEdit: false,
    })
  })

  it('offers a Scheduled work order rescheduling and cancelling, and editing only by cancelling first', () => {
    expect(workOrderActions('Scheduled')).toEqual({
      edit: false,
      schedule: false,
      reschedule: true,
      cancelAppointment: true,
      cancelAndEdit: true,
    })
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
