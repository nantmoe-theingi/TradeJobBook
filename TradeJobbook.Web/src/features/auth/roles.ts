import type { CurrentUserResponse, Role } from '../../api/types.ts'
import type { Route } from '../../routing/routes.ts'

const roleLabels: Record<Role, string> = {
  BusinessOwner: 'Business Owner',
  Administrator: 'Administrator',
  Technician: 'Technician',
}

/** "Business Owner", "Administrator", or "Technician"; several roles are joined with commas. */
export function roleLabel(user: CurrentUserResponse): string {
  return user.roles.map((role) => roleLabels[role] ?? role).join(', ')
}

/**
 * Whether the user may use the office screens: record and review service requests, manage work orders, scheduling
 * and technicians. This only decides what the screen shows; the API enforces the same rule on every request.
 */
export function canUseOfficeScreens(user: CurrentUserResponse): boolean {
  return user.roles.includes('BusinessOwner') || user.roles.includes('Administrator')
}

/** Whether the user may use the technician's My jobs screens (their own appointments only). */
export function canUseTechnicianScreens(user: CurrentUserResponse): boolean {
  return user.roles.includes('Technician')
}

/** Whether the user may record service requests (Scenario 1): the same office roles. */
export function canCreateServiceRequests(user: CurrentUserResponse): boolean {
  return canUseOfficeScreens(user)
}

export interface NavigationItem {
  label: string
  route: Route
  /** Pages that count as being in this section, for highlighting the current one. */
  section: Route['page'][]
}

const officeNavigation: NavigationItem[] = [
  { label: 'New request', route: { page: 'newRequest' }, section: ['newRequest'] },
  { label: 'Requests', route: { page: 'requests', status: null }, section: ['requests', 'request'] },
  { label: 'Work orders', route: { page: 'workOrders', status: null }, section: ['workOrders', 'workOrder'] },
  { label: 'Schedule', route: { page: 'schedule', week: null, tradeTypeId: null }, section: ['schedule'] },
  { label: 'Technicians', route: { page: 'technicians' }, section: ['technicians', 'technician'] },
]

const technicianNavigation: NavigationItem[] = [{ label: 'My jobs', route: { page: 'myJobs', from: null }, section: ['myJobs', 'myJob'] }]

/** The main menu for the user's roles. */
export function navigationFor(user: CurrentUserResponse): NavigationItem[] {
  return [...(canUseOfficeScreens(user) ? officeNavigation : []), ...(canUseTechnicianScreens(user) ? technicianNavigation : [])]
}

type TechnicianRoute = Extract<Route, { page: 'myJobs' | 'myJob' }>
type OfficeRoute = Exclude<Route, { page: 'home' | 'changePassword' | 'notFound' } | TechnicianRoute>

/** What to show for an address. */
export type Screen =
  | { kind: 'changePassword'; required: boolean }
  | { kind: 'office'; route: OfficeRoute }
  | { kind: 'technician'; route: TechnicianRoute }
  | { kind: 'noAccess' }
  | { kind: 'notFound' }

/**
 * Decides what the signed-in user sees at an address. While a temporary password must be changed, that is the only
 * screen (the API blocks everything else too). Office pages need an office role and My jobs the Technician role. The
 * home page opens the request inbox for office roles and My jobs for technicians.
 */
export function resolveScreen(user: CurrentUserResponse, route: Route): Screen {
  if (user.passwordChangeRequired) {
    return { kind: 'changePassword', required: true }
  }

  if (route.page === 'changePassword') {
    return { kind: 'changePassword', required: false }
  }

  switch (route.page) {
    case 'notFound':
      return { kind: 'notFound' }
    case 'home':
      if (canUseOfficeScreens(user)) return { kind: 'office', route: { page: 'requests', status: null } }
      if (canUseTechnicianScreens(user)) return { kind: 'technician', route: { page: 'myJobs', from: null } }
      return { kind: 'noAccess' }
    case 'myJobs':
    case 'myJob':
      return canUseTechnicianScreens(user) ? { kind: 'technician', route } : { kind: 'noAccess' }
    default:
      return canUseOfficeScreens(user) ? { kind: 'office', route } : { kind: 'noAccess' }
  }
}
