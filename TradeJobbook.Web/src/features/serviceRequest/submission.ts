import type { CreateServiceRequestInput, CustomerResponse, PropertyResponse } from '../../api/types.ts'
import type { JobDetails } from './jobDetails.ts'

/**
 * Turns the answers collected across the steps into the API client's input.
 * Returns null if something required is missing (the steps normally prevent this).
 * The API still validates everything when the request is sent.
 */
export function buildCreateServiceRequestInput(
  customer: CustomerResponse | null,
  property: PropertyResponse | null,
  jobDetails: JobDetails,
  photos: File[],
): CreateServiceRequestInput | null {
  if (!customer || !property || !jobDetails.tradeType || !jobDetails.serviceCategory || !jobDetails.source) {
    return null
  }

  return {
    customerId: customer.id,
    propertyId: property.id,
    tradeTypeId: jobDetails.tradeType.id,
    serviceCategoryId: jobDetails.serviceCategory.id,
    title: jobDetails.title,
    description: jobDetails.description,
    priority: jobDetails.priority,
    source: jobDetails.source,
    preferredServiceDate: jobDetails.preferredServiceDate === '' ? null : jobDetails.preferredServiceDate,
    photos,
  }
}
