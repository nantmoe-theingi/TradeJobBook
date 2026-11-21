import type { CurrentUserResponse, Role } from '../../api/types.ts'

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
 * Whether the user may record service requests. This only decides what the screen shows;
 * the API enforces the same rule on every request.
 */
export function canCreateServiceRequests(user: CurrentUserResponse): boolean {
  return user.roles.includes('BusinessOwner') || user.roles.includes('Administrator')
}
