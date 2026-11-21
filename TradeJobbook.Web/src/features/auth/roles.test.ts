import { describe, expect, it } from 'vitest'
import type { CurrentUserResponse, Role } from '../../api/types.ts'
import { canCreateServiceRequests, roleLabel } from './roles.ts'

function userWith(...roles: Role[]): CurrentUserResponse {
  return { id: 'user-1', email: 'user@example.co.nz', displayName: 'Test User', roles }
}

describe('canCreateServiceRequests', () => {
  it('allows Business Owners and Administrators', () => {
    expect(canCreateServiceRequests(userWith('BusinessOwner'))).toBe(true)
    expect(canCreateServiceRequests(userWith('Administrator'))).toBe(true)
  })

  it('does not allow Technicians or users without a role', () => {
    expect(canCreateServiceRequests(userWith('Technician'))).toBe(false)
    expect(canCreateServiceRequests(userWith())).toBe(false)
  })
})

describe('roleLabel', () => {
  it('shows readable role names', () => {
    expect(roleLabel(userWith('BusinessOwner'))).toBe('Business Owner')
    expect(roleLabel(userWith('Administrator', 'Technician'))).toBe('Administrator, Technician')
  })
})
