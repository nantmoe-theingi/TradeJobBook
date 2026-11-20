import type { CustomerResponse } from '../../api/types.ts'

/** "Jane Smith", "ACME Ltd", or "Jane Smith (ACME Ltd)" when both are present. */
export function customerName(customer: CustomerResponse): string {
  const personName = [customer.firstName, customer.lastName].filter(Boolean).join(' ')

  if (personName && customer.companyName) {
    return `${personName} (${customer.companyName})`
  }
  return personName || customer.companyName || 'Unnamed customer'
}

/** "021 555 1234 · jane@example.co.nz", or whichever contact method exists. */
export function customerContact(customer: CustomerResponse): string {
  return [customer.phone, customer.email].filter(Boolean).join(' · ')
}
