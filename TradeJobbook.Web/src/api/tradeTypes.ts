import { apiRequest } from './client.ts'
import type { Id, ServiceCategoryResponse, TradeTypeResponse } from './types.ts'

/** GET /api/trade-types — active trade types, sorted by name. */
export function listTradeTypes(signal?: AbortSignal): Promise<TradeTypeResponse[]> {
  return apiRequest<TradeTypeResponse[]>('/api/trade-types', { signal })
}

/** GET /api/trade-types/{tradeTypeId}/service-categories — active categories, sorted by name. */
export function listServiceCategories(tradeTypeId: Id, signal?: AbortSignal): Promise<ServiceCategoryResponse[]> {
  return apiRequest<ServiceCategoryResponse[]>(
    `/api/trade-types/${encodeURIComponent(tradeTypeId)}/service-categories`,
    { signal },
  )
}
