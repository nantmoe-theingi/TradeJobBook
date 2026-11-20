import { useState } from 'react'
import type { CustomerResponse } from '../../api/types.ts'
import { CustomerStep } from './CustomerStep.tsx'

/**
 * Scenario 1: an administrator records a service request received by phone or email.
 * Holds the choices made so far. Only the Customer step exists at this stage; later steps
 * (property, job details, photos, review) will be added here.
 */
export function NewServiceRequestPage() {
  const [customer, setCustomer] = useState<CustomerResponse | null>(null)

  return (
    <main>
      <header className="page-header">
        <h1>New service request</h1>
        <p className="page-subtitle">Record a plumbing or electrical job received by phone or email.</p>
      </header>

      <section aria-labelledby="step-customer-heading">
        <h2 id="step-customer-heading" className="step-heading">
          <span className="step-number">1</span> Customer
        </h2>
        <CustomerStep selectedCustomer={customer} onSelect={setCustomer} />
      </section>
    </main>
  )
}
