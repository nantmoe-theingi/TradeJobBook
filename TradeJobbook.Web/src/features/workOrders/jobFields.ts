import type { Id, ServiceRequestPriority, WorkOrderResponse } from '../../api/types.ts'

/** The job details of a work order, as edited when converting a request or editing a Draft work order. */
export interface JobFieldsValue {
  tradeTypeId: Id
  serviceCategoryId: Id
  priority: ServiceRequestPriority
  title: string
  description: string
  estimatedDurationMinutes: number
}

/** True when every field needed to save has a value. */
export function isJobFieldsComplete(value: JobFieldsValue): boolean {
  return value.tradeTypeId !== '' && value.serviceCategoryId !== '' && value.title.trim() !== '' && value.description.trim() !== ''
}

/** The edit form's starting values: the work order as it is now. */
export function jobFieldsOf(workOrder: WorkOrderResponse): JobFieldsValue {
  return {
    tradeTypeId: workOrder.tradeType.id,
    serviceCategoryId: workOrder.serviceCategory.id,
    priority: workOrder.priority,
    title: workOrder.title,
    description: workOrder.description,
    estimatedDurationMinutes: workOrder.estimatedDurationMinutes,
  }
}
