import { describe, expect, it } from 'vitest'
import { parseRoute, routeHref } from './routes.ts'
import type { Route } from './routes.ts'

describe('parseRoute', () => {
  it('reads every page', () => {
    expect(parseRoute('')).toEqual({ page: 'home' })
    expect(parseRoute('#/')).toEqual({ page: 'home' })
    expect(parseRoute('#/requests/new')).toEqual({ page: 'newRequest' })
    expect(parseRoute('#/requests?status=Reviewed')).toEqual({ page: 'requests', status: 'Reviewed' })
    expect(parseRoute('#/requests/abc')).toEqual({ page: 'request', id: 'abc' })
    expect(parseRoute('#/work-orders?status=Draft')).toEqual({ page: 'workOrders', status: 'Draft' })
    expect(parseRoute('#/work-orders/w1')).toEqual({ page: 'workOrder', id: 'w1' })
    expect(parseRoute('#/schedule?week=2026-11-23&trade=t1')).toEqual({ page: 'schedule', week: '2026-11-23', tradeTypeId: 't1' })
    expect(parseRoute('#/technicians')).toEqual({ page: 'technicians' })
    expect(parseRoute('#/technicians/t9')).toEqual({ page: 'technician', id: 't9' })
    expect(parseRoute('#/change-password')).toEqual({ page: 'changePassword' })
    expect(parseRoute('#/my-jobs')).toEqual({ page: 'myJobs', from: null })
    expect(parseRoute('#/my-jobs?from=2026-11-23')).toEqual({ page: 'myJobs', from: '2026-11-23' })
    expect(parseRoute('#/my-jobs/a1')).toEqual({ page: 'myJob', id: 'a1' })
  })

  it('ignores unknown or malformed filter values rather than failing', () => {
    expect(parseRoute('#/requests?status=Archived')).toEqual({ page: 'requests', status: null })
    expect(parseRoute('#/work-orders')).toEqual({ page: 'workOrders', status: null })
    expect(parseRoute('#/schedule?week=next')).toEqual({ page: 'schedule', week: null, tradeTypeId: null })
  })

  it('treats unknown addresses as not found', () => {
    expect(parseRoute('#/invoices')).toEqual({ page: 'notFound' })
    expect(parseRoute('#/requests/a/b')).toEqual({ page: 'notFound' })
  })
})

describe('routeHref', () => {
  const routes: Route[] = [
    { page: 'home' },
    { page: 'newRequest' },
    { page: 'requests', status: null },
    { page: 'requests', status: 'New' },
    { page: 'request', id: 'r 1' },
    { page: 'workOrders', status: 'Scheduled' },
    { page: 'workOrder', id: 'w1' },
    { page: 'schedule', week: '2026-11-23', tradeTypeId: null },
    { page: 'schedule', week: null, tradeTypeId: 't1' },
    { page: 'technicians' },
    { page: 'technician', id: 't1' },
    { page: 'changePassword' },
    { page: 'myJobs', from: null },
    { page: 'myJobs', from: '2026-11-23' },
    { page: 'myJob', id: 'a1' },
  ]

  it.each(routes)('leads back to the same page: %o', (route) => {
    expect(parseRoute(routeHref(route))).toEqual(route)
  })

  it('builds readable addresses', () => {
    expect(routeHref({ page: 'requests', status: 'New' })).toBe('#/requests?status=New')
    expect(routeHref({ page: 'schedule', week: '2026-11-23', tradeTypeId: 't1' })).toBe('#/schedule?week=2026-11-23&trade=t1')
  })
})
