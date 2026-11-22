import { describe, expect, it } from 'vitest'
import type { CurrentUserResponse, Role } from '../../api/types.ts'
import { canCreateServiceRequests, navigationFor, resolveScreen, roleLabel } from './roles.ts'

function userWith(...roles: Role[]): CurrentUserResponse {
  return { id: 'user-1', email: 'user@example.co.nz', displayName: 'Test User', roles, passwordChangeRequired: false }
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

describe('navigationFor', () => {
  it('gives office roles every office section', () => {
    const labels = (role: Role) => navigationFor(userWith(role)).map((item) => item.label)

    expect(labels('BusinessOwner')).toEqual(['New request', 'Requests', 'Work orders', 'Schedule', 'Technicians'])
    expect(labels('Administrator')).toEqual(labels('BusinessOwner'))
  })

  it('gives technicians My jobs only', () => {
    expect(navigationFor(userWith('Technician')).map((item) => item.label)).toEqual(['My jobs'])
  })

  it('gives nothing to a user without a role', () => {
    expect(navigationFor(userWith())).toEqual([])
  })
})

describe('resolveScreen', () => {
  it('shows only the change-password screen while a temporary password must be changed, whatever the address', () => {
    const mustChange = { ...userWith('Administrator'), passwordChangeRequired: true }

    expect(resolveScreen(mustChange, { page: 'workOrders', status: null })).toEqual({ kind: 'changePassword', required: true })
    expect(resolveScreen({ ...userWith('Technician'), passwordChangeRequired: true }, { page: 'home' })).toEqual({
      kind: 'changePassword',
      required: true,
    })
  })

  it('lets anyone open change password voluntarily', () => {
    expect(resolveScreen(userWith('Technician'), { page: 'changePassword' })).toEqual({ kind: 'changePassword', required: false })
  })

  it('opens the request inbox as the office home page', () => {
    expect(resolveScreen(userWith('Administrator'), { page: 'home' })).toEqual({
      kind: 'office',
      route: { page: 'requests', status: null },
    })
  })

  it('shows office pages to office roles only', () => {
    const route = { page: 'technician', id: 't1' } as const

    expect(resolveScreen(userWith('BusinessOwner'), route)).toEqual({ kind: 'office', route })
    expect(resolveScreen(userWith('Technician'), route)).toEqual({ kind: 'noAccess' })
  })

  it('opens My jobs as the technician home page, and shows My jobs to technicians only', () => {
    const myJob = { page: 'myJob', id: 'a1' } as const

    expect(resolveScreen(userWith('Technician'), { page: 'home' })).toEqual({ kind: 'technician', route: { page: 'myJobs', from: null } })
    expect(resolveScreen(userWith('Technician'), myJob)).toEqual({ kind: 'technician', route: myJob })
    expect(resolveScreen(userWith('Administrator'), myJob)).toEqual({ kind: 'noAccess' })
    expect(resolveScreen(userWith(), { page: 'home' })).toEqual({ kind: 'noAccess' })
  })

  it('reports unknown addresses as not found', () => {
    expect(resolveScreen(userWith('Administrator'), { page: 'notFound' })).toEqual({ kind: 'notFound' })
  })
})
