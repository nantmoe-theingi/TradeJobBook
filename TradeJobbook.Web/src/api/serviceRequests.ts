import { postForm } from './client.ts'
import type { CreateServiceRequestInput, ServiceRequestResponse } from './types.ts'

/**
 * POST /api/service-requests as multipart/form-data.
 * Field names match the API's CreateServiceRequestForm; photos are sent as repeated "photos" parts.
 */
export function createServiceRequest(input: CreateServiceRequestInput): Promise<ServiceRequestResponse> {
  const form = new FormData()

  form.append('customerId', input.customerId)
  form.append('propertyId', input.propertyId)
  form.append('tradeTypeId', input.tradeTypeId)
  form.append('serviceCategoryId', input.serviceCategoryId)
  form.append('title', input.title)
  form.append('description', input.description)
  form.append('priority', input.priority)
  form.append('source', input.source)

  if (input.preferredServiceDate) {
    form.append('preferredServiceDate', input.preferredServiceDate)
  }

  for (const photo of input.photos) {
    form.append('photos', photo, photo.name)
  }

  return postForm<ServiceRequestResponse>('/api/service-requests', form)
}
