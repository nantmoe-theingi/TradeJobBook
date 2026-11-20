import { describe, expect, it } from 'vitest'
import { emptyJobDetails, isJobDetailsComplete } from './jobDetails.ts'
import type { JobDetails } from './jobDetails.ts'

const TODAY = '2026-11-20'

const complete: JobDetails = {
  ...emptyJobDetails,
  tradeType: { id: 'trade-1', name: 'Plumbing' },
  serviceCategory: { id: 'cat-1', tradeTypeId: 'trade-1', name: 'Blocked drain' },
  title: 'Blocked sink',
  description: 'Kitchen sink is blocked',
  source: 'Phone',
}

describe('emptyJobDetails', () => {
  it('starts with Normal priority and nothing else chosen', () => {
    expect(emptyJobDetails).toEqual({
      tradeType: null,
      serviceCategory: null,
      title: '',
      description: '',
      priority: 'Normal',
      source: null,
      preferredServiceDate: '',
    })
  })
})

describe('isJobDetailsComplete', () => {
  it('is false for the empty form', () => {
    expect(isJobDetailsComplete(emptyJobDetails, TODAY)).toBe(false)
  })

  it('is true when every required field is filled and no date is given', () => {
    expect(isJobDetailsComplete(complete, TODAY)).toBe(true)
  })

  it('allows a preferred date of today or later', () => {
    expect(isJobDetailsComplete({ ...complete, preferredServiceDate: TODAY }, TODAY)).toBe(true)
    expect(isJobDetailsComplete({ ...complete, preferredServiceDate: '2026-12-01' }, TODAY)).toBe(true)
  })

  it('does not allow a preferred date in the past', () => {
    expect(isJobDetailsComplete({ ...complete, preferredServiceDate: '2026-11-19' }, TODAY)).toBe(false)
  })

  it.each([
    ['trade type', { tradeType: null }],
    ['service category', { serviceCategory: null }],
    ['title', { title: '   ' }],
    ['description', { description: '' }],
    ['received by', { source: null }],
  ] as const)('is false when the %s is missing', (_field, missing) => {
    expect(isJobDetailsComplete({ ...complete, ...missing }, TODAY)).toBe(false)
  })
})
