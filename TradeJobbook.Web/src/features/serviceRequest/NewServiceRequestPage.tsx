import { useState } from 'react'
import type { CustomerResponse, PropertyResponse } from '../../api/types.ts'
import { CustomerStep } from './CustomerStep.tsx'
import { customerContact, customerName } from './customerDisplay.ts'
import { PropertyStep } from './PropertyStep.tsx'

type Step = 'customer' | 'property'

const steps: { key: Step; label: string }[] = [
  { key: 'customer', label: 'Customer' },
  { key: 'property', label: 'Property' },
]

/**
 * Scenario 1: an administrator records a service request received by phone or email.
 * Holds the choices made so far and which step is shown. Only the Customer and Property steps
 * exist at this stage; job details, photos, and review will be added here.
 */
export function NewServiceRequestPage() {
  const [currentStep, setCurrentStep] = useState<Step>('customer')
  const [customer, setCustomer] = useState<CustomerResponse | null>(null)
  const [property, setProperty] = useState<PropertyResponse | null>(null)

  // A property belongs to one customer, so any change of customer clears the chosen property.
  function handleCustomerChange(next: CustomerResponse | null) {
    if (next?.id !== customer?.id) {
      setProperty(null)
    }
    setCustomer(next)
  }

  const currentIndex = steps.findIndex((step) => step.key === currentStep)

  return (
    <main>
      <header className="page-header">
        <h1>New service request</h1>
        <p className="page-subtitle">Record a plumbing or electrical job received by phone or email.</p>
      </header>

      <ol className="progress" aria-label="Progress">
        {steps.map((step, index) => (
          <li
            key={step.key}
            className={index === currentIndex ? 'progress-current' : index < currentIndex ? 'progress-done' : undefined}
            aria-current={index === currentIndex ? 'step' : undefined}
          >
            <span className="step-number">{index + 1}</span> {step.label}
          </li>
        ))}
      </ol>

      {currentStep === 'customer' && (
        <section aria-labelledby="step-customer-heading">
          <h2 id="step-customer-heading" className="step-heading">
            <span className="step-number">1</span> Customer
          </h2>
          <CustomerStep selectedCustomer={customer} onSelect={handleCustomerChange} />

          <div className="step-navigation">
            <button type="button" className="button" disabled={!customer} onClick={() => setCurrentStep('property')}>
              Next: Property
            </button>
            {!customer && <span className="status-text">Select or register a customer to continue.</span>}
          </div>
        </section>
      )}

      {currentStep === 'property' && customer && (
        <section aria-labelledby="step-property-heading">
          <h2 id="step-property-heading" className="step-heading">
            <span className="step-number">2</span> Property
          </h2>
          <p className="step-context">
            For <strong>{customerName(customer)}</strong>
            {customerContact(customer) && <> · {customerContact(customer)}</>}
          </p>
          <PropertyStep customerId={customer.id} selectedProperty={property} onSelect={setProperty} />

          <div className="step-navigation">
            <button type="button" className="button button-secondary" onClick={() => setCurrentStep('customer')}>
              Back: Customer
            </button>
            {property && <span className="status-text">Job details is the next step (not built yet).</span>}
          </div>
        </section>
      )}
    </main>
  )
}
