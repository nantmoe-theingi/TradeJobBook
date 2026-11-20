import { useEffect, useRef } from 'react'
import type { CustomerResponse, PropertyResponse, ServiceRequestResponse } from '../../api/types.ts'
import { formatDateOnly } from '../../utils/newZealandDate.ts'
import { customerName } from './customerDisplay.ts'
import type { JobDetails } from './jobDetails.ts'
import { propertyAddress } from './propertyDisplay.ts'

interface ConfirmationViewProps {
  created: ServiceRequestResponse
  customer: CustomerResponse
  property: PropertyResponse
  jobDetails: JobDetails
  onStartAnother: () => void
}

/** Scenario 1, step 10: show the generated reference number for the saved request. */
export function ConfirmationView({ created, customer, property, jobDetails, onStartAnother }: ConfirmationViewProps) {
  const heading = useRef<HTMLHeadingElement>(null)

  // Move focus to the confirmation so keyboard and screen reader users know the request was saved.
  useEffect(() => {
    heading.current?.focus()
  }, [])

  const photoCount = created.attachments.length

  return (
    <section className="card confirmation" aria-labelledby="confirmation-heading">
      <h2 id="confirmation-heading" ref={heading} tabIndex={-1}>
        Service request created
      </h2>
      <p className="reference-label">Reference number</p>
      <p className="reference-number">{created.referenceNumber}</p>

      <dl className="review-list">
        <dt>Title</dt>
        <dd>{created.title}</dd>
        <dt>Customer</dt>
        <dd>{customerName(customer)}</dd>
        <dt>Property</dt>
        <dd>{propertyAddress(property)}</dd>
        <dt>Job</dt>
        <dd>
          {jobDetails.tradeType?.name} · {jobDetails.serviceCategory?.name}
        </dd>
        <dt>Priority</dt>
        <dd>{created.priority}</dd>
        <dt>Preferred date</dt>
        <dd>{created.preferredServiceDate ? formatDateOnly(created.preferredServiceDate) : 'Not specified'}</dd>
        <dt>Photos</dt>
        <dd>{photoCount === 0 ? 'None' : `${photoCount} attached`}</dd>
        <dt>Status</dt>
        <dd>{created.status}</dd>
      </dl>

      <div className="actions">
        <button type="button" className="button" onClick={onStartAnother}>
          Start another request
        </button>
      </div>
    </section>
  )
}
