import type { Id, ServiceRequestStatus, WorkOrderStatus } from '../api/types.ts'

// The app's pages and their addresses. Addresses live after the "#" (for example "#/work-orders/abc"), so the browser
// never asks the server for them: no server configuration is needed, and back/forward and bookmarks just work.

export type Route =
  | { page: 'home' }
  | { page: 'newRequest' }
  | { page: 'requests'; status: ServiceRequestStatus | null }
  | { page: 'request'; id: Id }
  | { page: 'workOrders'; status: WorkOrderStatus | null }
  | { page: 'workOrder'; id: Id }
  | { page: 'schedule'; week: string | null; tradeTypeId: Id | null }
  | { page: 'technicians' }
  | { page: 'technician'; id: Id }
  | { page: 'myJobs'; from: string | null }
  | { page: 'myJob'; id: Id }
  | { page: 'changePassword' }
  | { page: 'notFound' }

const requestStatuses: ServiceRequestStatus[] = ['New', 'Reviewed', 'Converted']
const workOrderStatuses: WorkOrderStatus[] = ['Draft', 'Scheduled']
const datePattern = /^\d{4}-\d{2}-\d{2}$/

/** Reads a location hash such as "#/requests?status=New". Anything unrecognised is notFound. */
export function parseRoute(hash: string): Route {
  const [path, queryString = ''] = hash.replace(/^#/, '').split('?')
  const query = new URLSearchParams(queryString)
  const segments = path.split('/').filter(Boolean).map(decodeURIComponent)

  const oneOf = <T extends string>(value: string | null, allowed: T[]): T | null =>
    allowed.includes(value as T) ? (value as T) : null

  switch (segments[0]) {
    case undefined:
      return { page: 'home' }
    case 'requests':
      if (segments.length === 1) return { page: 'requests', status: oneOf(query.get('status'), requestStatuses) }
      if (segments[1] === 'new' && segments.length === 2) return { page: 'newRequest' }
      return segments.length === 2 ? { page: 'request', id: segments[1] } : { page: 'notFound' }
    case 'work-orders':
      if (segments.length === 1) return { page: 'workOrders', status: oneOf(query.get('status'), workOrderStatuses) }
      return segments.length === 2 ? { page: 'workOrder', id: segments[1] } : { page: 'notFound' }
    case 'schedule': {
      const week = query.get('week')
      return segments.length === 1
        ? { page: 'schedule', week: week && datePattern.test(week) ? week : null, tradeTypeId: query.get('trade') || null }
        : { page: 'notFound' }
    }
    case 'technicians':
      if (segments.length === 1) return { page: 'technicians' }
      return segments.length === 2 ? { page: 'technician', id: segments[1] } : { page: 'notFound' }
    case 'my-jobs': {
      if (segments.length === 2) return { page: 'myJob', id: segments[1] }
      const from = query.get('from')
      return segments.length === 1 ? { page: 'myJobs', from: from && datePattern.test(from) ? from : null } : { page: 'notFound' }
    }
    case 'change-password':
      return segments.length === 1 ? { page: 'changePassword' } : { page: 'notFound' }
    default:
      return { page: 'notFound' }
  }
}

/** The address of a page, for links: routeHref(parseRoute(x)) always leads back to the same page. */
export function routeHref(route: Route): string {
  const withQuery = (path: string, query: Record<string, string | null>) => {
    const params = new URLSearchParams(Object.entries(query).filter((entry): entry is [string, string] => entry[1] !== null))
    const text = params.toString()
    return text ? `#${path}?${text}` : `#${path}`
  }
  const id = (value: Id) => encodeURIComponent(value)

  switch (route.page) {
    case 'home':
      return '#/'
    case 'newRequest':
      return '#/requests/new'
    case 'requests':
      return withQuery('/requests', { status: route.status })
    case 'request':
      return `#/requests/${id(route.id)}`
    case 'workOrders':
      return withQuery('/work-orders', { status: route.status })
    case 'workOrder':
      return `#/work-orders/${id(route.id)}`
    case 'schedule':
      return withQuery('/schedule', { week: route.week, trade: route.tradeTypeId })
    case 'technicians':
      return '#/technicians'
    case 'technician':
      return `#/technicians/${id(route.id)}`
    case 'myJobs':
      return withQuery('/my-jobs', { from: route.from })
    case 'myJob':
      return `#/my-jobs/${id(route.id)}`
    case 'changePassword':
      return '#/change-password'
    case 'notFound':
      return '#/'
  }
}
