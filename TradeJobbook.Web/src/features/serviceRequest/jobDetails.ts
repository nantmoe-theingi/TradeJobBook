import type {
  ServiceCategoryResponse,
  ServiceRequestPriority,
  ServiceRequestSource,
  TradeTypeResponse,
} from '../../api/types.ts'

/** The Job details step's answers, held on the page until the request is submitted. */
export interface JobDetails {
  tradeType: TradeTypeResponse | null
  serviceCategory: ServiceCategoryResponse | null
  title: string
  description: string
  priority: ServiceRequestPriority
  source: ServiceRequestSource | null
  /** "yyyy-MM-dd", or "" when no preferred date is given. */
  preferredServiceDate: string
}

export const emptyJobDetails: JobDetails = {
  tradeType: null,
  serviceCategory: null,
  title: '',
  description: '',
  priority: 'Normal',
  source: null,
  preferredServiceDate: '',
}

/** Same limits as the backend (ServiceRequest.TitleMaxLength and DescriptionMaxLength). */
export const TITLE_MAX_LENGTH = 200
export const DESCRIPTION_MAX_LENGTH = 4000

export const priorities: ServiceRequestPriority[] = ['Low', 'Normal', 'High', 'Urgent']
export const sources: ServiceRequestSource[] = ['Phone', 'Email']

/**
 * True when everything required to continue has been filled in. This only controls the Next button;
 * the API still checks every rule when the request is submitted.
 */
export function isJobDetailsComplete(details: JobDetails, today: string): boolean {
  return (
    details.tradeType !== null &&
    details.serviceCategory !== null &&
    details.title.trim() !== '' &&
    details.description.trim() !== '' &&
    details.source !== null &&
    (details.preferredServiceDate === '' || details.preferredServiceDate >= today)
  )
}
