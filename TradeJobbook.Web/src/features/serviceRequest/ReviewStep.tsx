import { useState } from 'react'
import { ApiError } from '../../api/client.ts'
import { createServiceRequest } from '../../api/serviceRequests.ts'
import type { CustomerResponse, PropertyResponse, ServiceRequestResponse } from '../../api/types.ts'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { formatDateOnly } from '../../utils/newZealandDate.ts'
import { customerContact, customerName } from './customerDisplay.ts'
import type { JobDetails } from './jobDetails.ts'
import { PhotoPreview } from './PhotoPreview.tsx'
import { formatFileSize, photoTypeLabel } from './photos.ts'
import { propertyAddress } from './propertyDisplay.ts'
import { buildCreateServiceRequestInput } from './submission.ts'

export type EditableStep = 'customer' | 'property' | 'jobDetails' | 'photos'

interface SubmitError {
  message: string
  /** Every field-level message from the API, when it returned more than one. */
  details: string[]
}

interface ReviewStepProps {
  customer: CustomerResponse
  property: PropertyResponse
  jobDetails: JobDetails
  photos: File[]
  onEdit: (step: EditableStep) => void
  onSubmitted: (created: ServiceRequestResponse) => void
  /** Lets the page disable its own navigation while the request is being sent. */
  onSubmittingChange: (submitting: boolean) => void
}

function toSubmitError(error: unknown): SubmitError {
  const details = error instanceof ApiError ? Object.values(error.fieldErrors).flat() : []

  return { message: toErrorMessage(error), details: details.length > 1 ? details : [] }
}

/**
 * Scenario 1, step 9: review everything, then save the request. The answers live on the page,
 * so if saving fails nothing is lost and the administrator can fix the problem and try again.
 */
export function ReviewStep({ customer, property, jobDetails, photos, onEdit, onSubmitted, onSubmittingChange }: ReviewStepProps) {
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<SubmitError | null>(null)

  async function handleSubmit() {
    if (submitting) {
      return
    }

    const input = buildCreateServiceRequestInput(customer, property, jobDetails, photos)

    if (!input) {
      setError({ message: 'Some required details are missing. Go back and complete each step.', details: [] })
      return
    }

    setSubmitting(true)
    onSubmittingChange(true)
    setError(null)

    try {
      const created = await createServiceRequest(input)
      onSubmitted(created)
    } catch (caught) {
      setError(toSubmitError(caught))
      setSubmitting(false)
      onSubmittingChange(false)
    }
  }

  const editButton = (step: EditableStep, label: string) => (
    <button type="button" className="link-button" onClick={() => onEdit(step)} disabled={submitting} aria-label={`Edit ${label}`}>
      Edit
    </button>
  )

  return (
    <div className="review">
      <section className="card review-section" aria-labelledby="review-customer-heading">
        <div className="review-section-header">
          <h3 id="review-customer-heading">Customer</h3>
          {editButton('customer', 'customer')}
        </div>
        <dl className="review-list">
          <dt>Name</dt>
          <dd>{customerName(customer)}</dd>
          <dt>Contact</dt>
          <dd>{customerContact(customer)}</dd>
        </dl>
      </section>

      <section className="card review-section" aria-labelledby="review-property-heading">
        <div className="review-section-header">
          <h3 id="review-property-heading">Property</h3>
          {editButton('property', 'property')}
        </div>
        <dl className="review-list">
          <dt>Address</dt>
          <dd>{propertyAddress(property)}</dd>
          {property.accessNotes && (
            <>
              <dt>Access notes</dt>
              <dd>{property.accessNotes}</dd>
            </>
          )}
        </dl>
      </section>

      <section className="card review-section" aria-labelledby="review-job-heading">
        <div className="review-section-header">
          <h3 id="review-job-heading">Job details</h3>
          {editButton('jobDetails', 'job details')}
        </div>
        <dl className="review-list">
          <dt>Trade type</dt>
          <dd>{jobDetails.tradeType?.name}</dd>
          <dt>Category</dt>
          <dd>{jobDetails.serviceCategory?.name}</dd>
          <dt>Title</dt>
          <dd>{jobDetails.title}</dd>
          <dt>Description</dt>
          <dd className="preserve-lines">{jobDetails.description}</dd>
          <dt>Priority</dt>
          <dd>{jobDetails.priority}</dd>
          <dt>Received by</dt>
          <dd>{jobDetails.source}</dd>
          <dt>Preferred date</dt>
          <dd>{jobDetails.preferredServiceDate ? formatDateOnly(jobDetails.preferredServiceDate) : 'Not specified'}</dd>
        </dl>
      </section>

      <section className="card review-section" aria-labelledby="review-photos-heading">
        <div className="review-section-header">
          <h3 id="review-photos-heading">Photos ({photos.length})</h3>
          {editButton('photos', 'photos')}
        </div>
        {photos.length === 0 ? (
          <p className="status-text">No photos attached.</p>
        ) : (
          <ul className="result-list" aria-label="Photos to attach">
            {photos.map((photo, index) => (
              <li key={`${index}-${photo.name}-${photo.lastModified}`} className="photo-item">
                <PhotoPreview file={photo} />
                <span className="photo-details">
                  <span className="result-name">{photo.name}</span>
                  <span className="result-detail">
                    {photoTypeLabel(photo)} · {formatFileSize(photo.size)}
                  </span>
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>

      {error && (
        <div className="error-message" role="alert">
          <strong>The service request was not saved.</strong> {error.message}
          {error.details.length > 0 && (
            <ul className="error-list">
              {error.details.map((detail) => (
                <li key={detail}>{detail}</li>
              ))}
            </ul>
          )}
          <p className="error-footnote">Everything you entered has been kept. Fix the problem and submit again.</p>
        </div>
      )}

      <div className="actions">
        <button type="button" className="button" onClick={handleSubmit} disabled={submitting}>
          {submitting ? 'Submitting…' : 'Submit service request'}
        </button>
        {submitting && (
          <span className="status-text" aria-live="polite">
            Saving the request{photos.length > 0 ? ' and uploading photos' : ''}…
          </span>
        )}
      </div>
    </div>
  )
}
