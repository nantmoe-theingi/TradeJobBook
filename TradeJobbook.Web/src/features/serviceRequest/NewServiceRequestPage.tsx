import { useState } from 'react'
import type { CustomerResponse, PropertyResponse, ServiceRequestResponse } from '../../api/types.ts'
import { newZealandToday } from '../../utils/newZealandDate.ts'
import { ConfirmationView } from './ConfirmationView.tsx'
import { CustomerStep } from './CustomerStep.tsx'
import { customerContact, customerName } from './customerDisplay.ts'
import { emptyJobDetails, isJobDetailsComplete } from './jobDetails.ts'
import type { JobDetails } from './jobDetails.ts'
import { JobDetailsStep } from './JobDetailsStep.tsx'
import { PhotosStep } from './PhotosStep.tsx'
import { propertyAddress } from './propertyDisplay.ts'
import { PropertyStep } from './PropertyStep.tsx'
import { ReviewStep } from './ReviewStep.tsx'

type Step = 'customer' | 'property' | 'jobDetails' | 'photos' | 'review'

const steps: { key: Step; label: string }[] = [
  { key: 'customer', label: 'Customer' },
  { key: 'property', label: 'Property' },
  { key: 'jobDetails', label: 'Job details' },
  { key: 'photos', label: 'Photos' },
  { key: 'review', label: 'Review' },
]

/**
 * Scenario 1: an administrator records a service request received by phone or email.
 * Holds every answer and the selected photos on this page, so moving between steps, or a failed
 * submission, never loses anything. Nothing is saved until "Submit service request" on the Review step.
 */
export function NewServiceRequestPage() {
  const [currentStep, setCurrentStep] = useState<Step>('customer')
  const [customer, setCustomer] = useState<CustomerResponse | null>(null)
  const [property, setProperty] = useState<PropertyResponse | null>(null)
  const [jobDetails, setJobDetails] = useState<JobDetails>(emptyJobDetails)
  const [photos, setPhotos] = useState<File[]>([])
  const [submitting, setSubmitting] = useState(false)
  const [created, setCreated] = useState<ServiceRequestResponse | null>(null)

  const today = newZealandToday()
  const jobDetailsComplete = isJobDetailsComplete(jobDetails, today)

  // A property belongs to one customer, so any change of customer clears the chosen property.
  function handleCustomerChange(next: CustomerResponse | null) {
    if (next?.id !== customer?.id) {
      setProperty(null)
    }
    setCustomer(next)
  }

  function goTo(step: Step) {
    setCurrentStep(step)
    window.scrollTo({ top: 0 })
  }

  function handleSubmitted(result: ServiceRequestResponse) {
    setSubmitting(false)
    setCreated(result)
    window.scrollTo({ top: 0 })
  }

  function startAnother() {
    setCreated(null)
    setCustomer(null)
    setProperty(null)
    setJobDetails(emptyJobDetails)
    setPhotos([])
    goTo('customer')
  }

  const currentIndex = steps.findIndex((step) => step.key === currentStep)

  // Once saved, show only the confirmation so the same request cannot be submitted twice.
  if (created && customer && property) {
    return (
      <main>
        <header className="page-header">
          <h1>New service request</h1>
        </header>
        <ConfirmationView
          created={created}
          customer={customer}
          property={property}
          jobDetails={jobDetails}
          onStartAnother={startAnother}
        />
      </main>
    )
  }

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
            <button type="button" className="button" disabled={!customer} onClick={() => goTo('property')}>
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
            <button type="button" className="button button-secondary" onClick={() => goTo('customer')}>
              Back: Customer
            </button>
            <button type="button" className="button" disabled={!property} onClick={() => goTo('jobDetails')}>
              Next: Job details
            </button>
            {!property && <span className="status-text">Select or add a property to continue.</span>}
          </div>
        </section>
      )}

      {currentStep === 'jobDetails' && customer && property && (
        <section aria-labelledby="step-job-details-heading">
          <h2 id="step-job-details-heading" className="step-heading">
            <span className="step-number">3</span> Job details
          </h2>
          <p className="step-context">
            For <strong>{customerName(customer)}</strong> at {propertyAddress(property)}
          </p>
          <JobDetailsStep value={jobDetails} onChange={setJobDetails} today={today} />

          <div className="step-navigation">
            <button type="button" className="button button-secondary" onClick={() => goTo('property')}>
              Back: Property
            </button>
            <button type="button" className="button" disabled={!jobDetailsComplete} onClick={() => goTo('photos')}>
              Next: Photos
            </button>
            {!jobDetailsComplete && (
              <span className="status-text">
                Choose a trade type and category, enter a title and description, and choose how the request was received
                to continue.
              </span>
            )}
          </div>
        </section>
      )}

      {currentStep === 'photos' && customer && property && (
        <section aria-labelledby="step-photos-heading">
          <h2 id="step-photos-heading" className="step-heading">
            <span className="step-number">4</span> Photos
          </h2>
          <p className="step-context">
            {jobDetails.title || 'Service request'} for <strong>{customerName(customer)}</strong>
          </p>
          <PhotosStep photos={photos} onChange={setPhotos} />

          <div className="step-navigation">
            <button type="button" className="button button-secondary" onClick={() => goTo('jobDetails')}>
              Back: Job details
            </button>
            <button type="button" className="button" onClick={() => goTo('review')}>
              Next: Review
            </button>
          </div>
        </section>
      )}

      {currentStep === 'review' && customer && property && (
        <section aria-labelledby="step-review-heading">
          <h2 id="step-review-heading" className="step-heading">
            <span className="step-number">5</span> Review and submit
          </h2>
          <p className="step-context">Check the details below, then submit to create the service request.</p>
          <ReviewStep
            customer={customer}
            property={property}
            jobDetails={jobDetails}
            photos={photos}
            onEdit={goTo}
            onSubmitted={handleSubmitted}
            onSubmittingChange={setSubmitting}
          />

          <div className="step-navigation">
            <button type="button" className="button button-secondary" onClick={() => goTo('photos')} disabled={submitting}>
              Back: Photos
            </button>
          </div>
        </section>
      )}
    </main>
  )
}
