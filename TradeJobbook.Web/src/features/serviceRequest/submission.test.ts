import { describe, expect, it } from 'vitest'
import type { CustomerResponse, PropertyResponse } from '../../api/types.ts'
import { emptyJobDetails } from './jobDetails.ts'
import type { JobDetails } from './jobDetails.ts'
import { buildCreateServiceRequestInput } from './submission.ts'

const customer: CustomerResponse = {
  id: 'cust-1',
  firstName: 'Jane',
  lastName: 'Smith',
  companyName: null,
  phone: '021 555 1234',
  email: null,
  notes: null,
  createdAtUtc: '2026-11-20T01:00:00Z',
}

const property: PropertyResponse = {
  id: 'prop-1',
  customerId: 'cust-1',
  streetAddress: '22 Queen Street',
  suburb: null,
  city: 'Auckland',
  postcode: '1010',
  accessNotes: null,
  createdAtUtc: '2026-11-20T01:00:00Z',
}

const jobDetails: JobDetails = {
  ...emptyJobDetails,
  tradeType: { id: 'trade-1', name: 'Plumbing' },
  serviceCategory: { id: 'cat-1', tradeTypeId: 'trade-1', name: 'Blocked drain' },
  title: 'Blocked sink',
  description: 'Kitchen sink\nis blocked',
  priority: 'High',
  source: 'Email',
  preferredServiceDate: '2026-11-25',
}

describe('buildCreateServiceRequestInput', () => {
  it('maps every answer to the API client input', () => {
    const photo = new File([new Uint8Array(3)], 'sink.jpg', { type: 'image/jpeg' })

    const input = buildCreateServiceRequestInput(customer, property, jobDetails, [photo])

    expect(input).toEqual({
      customerId: 'cust-1',
      propertyId: 'prop-1',
      tradeTypeId: 'trade-1',
      serviceCategoryId: 'cat-1',
      title: 'Blocked sink',
      description: 'Kitchen sink\nis blocked',
      priority: 'High',
      source: 'Email',
      preferredServiceDate: '2026-11-25',
      photos: [photo],
    })
    expect(input?.photos[0]).toBe(photo)
  })

  it('sends no preferred date as null', () => {
    expect(buildCreateServiceRequestInput(customer, property, { ...jobDetails, preferredServiceDate: '' }, [])?.preferredServiceDate).toBeNull()
  })

  it.each([
    ['customer', null, property, jobDetails],
    ['property', customer, null, jobDetails],
    ['trade type', customer, property, { ...jobDetails, tradeType: null }],
    ['service category', customer, property, { ...jobDetails, serviceCategory: null }],
    ['received by', customer, property, { ...jobDetails, source: null }],
  ] as const)('returns null when the %s is missing', (_missing, c, p, j) => {
    expect(buildCreateServiceRequestInput(c, p, j, [])).toBeNull()
  })
})
