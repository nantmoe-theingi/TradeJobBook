import { apiRequest } from './client.ts'
import type { DateOnlyString, Id, WeekScheduleResponse } from './types.ts'

/** GET /api/schedule/week — weekStart must be a Monday ("yyyy-MM-dd"). */
export function getWeekSchedule(weekStart: DateOnlyString, tradeTypeId: Id | null, signal?: AbortSignal): Promise<WeekScheduleResponse> {
  const trade = tradeTypeId ? `&tradeTypeId=${encodeURIComponent(tradeTypeId)}` : ''
  return apiRequest<WeekScheduleResponse>(`/api/schedule/week?start=${encodeURIComponent(weekStart)}${trade}`, { signal })
}
