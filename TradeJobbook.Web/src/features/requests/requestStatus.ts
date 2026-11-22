import type { ServiceRequestStatus } from '../../api/types.ts'

/** What the office does next with a request: New → review it; Reviewed → convert it; Converted → open its work order. */
export function nextRequestStep(status: ServiceRequestStatus): 'review' | 'convert' | 'openWorkOrder' {
  switch (status) {
    case 'New':
      return 'review'
    case 'Reviewed':
      return 'convert'
    case 'Converted':
      return 'openWorkOrder'
  }
}

export const requestStatusFilters: { label: string; status: ServiceRequestStatus | null }[] = [
  { label: 'All', status: null },
  { label: 'New', status: 'New' },
  { label: 'Reviewed', status: 'Reviewed' },
  { label: 'Converted', status: 'Converted' },
]
