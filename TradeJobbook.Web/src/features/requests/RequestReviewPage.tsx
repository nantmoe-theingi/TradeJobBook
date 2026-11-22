import { useState } from 'react'
import type { FormEvent } from 'react'
import { attachmentUrl, convertServiceRequest, getServiceRequest, reviewServiceRequest } from '../../api/requestReview.ts'
import type { ServiceRequestDetailsResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { isConflictError, toErrorMessage } from '../../components/toErrorMessage.ts'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { navigate } from '../../routing/useRoute.ts'
import { formatDateOnly } from '../../utils/newZealandDate.ts'
import { formatNzDateTime } from '../../utils/newZealandTime.ts'
import { JobFields } from '../workOrders/JobFields.tsx'
import { isJobFieldsComplete } from '../workOrders/jobFields.ts'
import type { JobFieldsValue } from '../workOrders/jobFields.ts'
import { nextRequestStep } from './requestStatus.ts'

const REVIEW_NOTE_MAX_LENGTH = 500
const DEFAULT_ESTIMATE_MINUTES = 60

/** One request with its photos: mark it reviewed, then convert it into a work order. */
export function RequestReviewPage({ id }: { id: string }) {
  const { state, reload, setData } = useApiData((signal) => getServiceRequest(id, signal), id)

  return (
    <main>
      <p className="breadcrumb">
        <Link route={{ page: 'requests', status: null }}>← Requests</Link>
      </p>
      <LoadingView state={state} onRetry={reload} loadingText="Loading request…">
        {(request) => <RequestDetails request={request} onChanged={setData} onReload={reload} />}
      </LoadingView>
    </main>
  )
}

interface RequestDetailsProps {
  request: ServiceRequestDetailsResponse
  onChanged: (request: ServiceRequestDetailsResponse) => void
  onReload: () => void
}

function RequestDetails({ request, onChanged, onReload }: RequestDetailsProps) {
  const step = nextRequestStep(request.status)

  return (
    <>
      <header className="page-header">
        <h1>
          {request.referenceNumber} <StatusBadge value={request.status} />
        </h1>
        <p className="page-subtitle">{request.title}</p>
      </header>

      <div className="detail-grid">
        <section className="card" aria-labelledby="request-job-heading">
          <h2 id="request-job-heading">Job</h2>
          <dl className="review-list">
            <dt>Trade</dt>
            <dd>
              {request.tradeType.name} · {request.serviceCategory.name}
            </dd>
            <dt>Priority</dt>
            <dd>
              <StatusBadge value={request.priority} />
            </dd>
            <dt>Description</dt>
            <dd className="preserve-lines">{request.description}</dd>
            <dt>Preferred date</dt>
            <dd>{request.preferredServiceDate ? formatDateOnly(request.preferredServiceDate) : 'None given'}</dd>
            <dt>Received</dt>
            <dd>
              {formatNzDateTime(request.createdAtUtc)} by {request.source.toLowerCase()}
            </dd>
          </dl>
        </section>

        <section className="card" aria-labelledby="request-customer-heading">
          <h2 id="request-customer-heading">Customer and property</h2>
          <dl className="review-list">
            <dt>Customer</dt>
            <dd>{request.customer.name}</dd>
            <dt>Contact</dt>
            <dd>{[request.customer.phone, request.customer.email].filter(Boolean).join(' · ') || 'None recorded'}</dd>
            <dt>Address</dt>
            <dd>{request.property.address}</dd>
            {request.property.accessNotes && (
              <>
                <dt>Access notes</dt>
                <dd className="preserve-lines">{request.property.accessNotes}</dd>
              </>
            )}
          </dl>
        </section>
      </div>

      <section className="card section" aria-labelledby="request-photos-heading">
        <h2 id="request-photos-heading">Photos</h2>
        {request.attachments.length === 0 ? (
          <p className="status-text">No photos were attached.</p>
        ) : (
          <ul className="photo-grid">
            {request.attachments.map((attachment) => {
              const url = attachmentUrl(request.id, attachment.id)
              // Browsers can't display HEIC (iPhone) photos, so those are offered as a download instead.
              const displayable = attachment.contentType === 'image/jpeg' || attachment.contentType === 'image/png'
              return (
                <li key={attachment.id}>
                  <a href={url} target="_blank" rel="noreferrer">
                    {displayable ? (
                      <img src={url} alt={attachment.originalFileName} loading="lazy" className="photo-large" />
                    ) : (
                      <span className="photo-large file-icon">
                        <span className="file-icon-label">HEIC</span>
                        <span>Open</span>
                      </span>
                    )}
                  </a>
                  <span className="cell-detail">{attachment.originalFileName}</span>
                </li>
              )
            })}
          </ul>
        )}
      </section>

      <section className="card section" aria-labelledby="request-review-heading">
        <h2 id="request-review-heading">Review</h2>
        {request.review ? (
          <p>
            Reviewed by <strong>{request.review.reviewedByName}</strong> on {formatNzDateTime(request.review.reviewedAtUtc)}.
            {request.review.note && <span className="preserve-lines"> Note: {request.review.note}</span>}
          </p>
        ) : (
          <ReviewForm request={request} onReviewed={onChanged} onReload={onReload} />
        )}
      </section>

      {step === 'convert' && (
        <section className="card section" aria-labelledby="request-convert-heading">
          <h2 id="request-convert-heading">Convert to work order</h2>
          <ConvertForm request={request} onReload={onReload} />
        </section>
      )}

      {step === 'openWorkOrder' && request.conversion && (
        <section className="card section selected-summary" aria-labelledby="request-converted-heading">
          <h2 id="request-converted-heading">Work order</h2>
          <p>
            Converted to{' '}
            <Link route={{ page: 'workOrder', id: request.conversion.workOrderId }}>
              {request.conversion.workOrderReferenceNumber}
            </Link>{' '}
            by {request.conversion.convertedByName} on {formatNzDateTime(request.conversion.convertedAtUtc)}.
          </p>
        </section>
      )}
    </>
  )
}

function ReviewForm({ request, onReviewed, onReload }: { request: ServiceRequestDetailsResponse; onReviewed: RequestDetailsProps['onChanged']; onReload: () => void }) {
  const [note, setNote] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<{ message: string; conflict: boolean } | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    try {
      onReviewed(await reviewServiceRequest(request.id, note.trim() || null))
    } catch (caught) {
      setError({ message: toErrorMessage(caught), conflict: isConflictError(caught) })
      setSaving(false)
    }
  }

  return (
    <form onSubmit={handleSubmit}>
      <p className="step-context">Check the job, customer details and photos above, then mark the request as reviewed.</p>
      <FormField id="review-note" label="Note (optional)" hint={`${note.length} / ${REVIEW_NOTE_MAX_LENGTH}`}>
        <textarea
          id="review-note"
          value={note}
          rows={3}
          maxLength={REVIEW_NOTE_MAX_LENGTH}
          onChange={(event) => setNote(event.target.value)}
          aria-describedby="review-note-hint"
        />
      </FormField>
      <ErrorMessage message={error?.message ?? null} />
      <div className="actions">
        {error?.conflict ? (
          <button type="button" className="button button-secondary" onClick={onReload}>
            Reload request
          </button>
        ) : (
          <button type="submit" className="button" disabled={saving}>
            {saving ? 'Saving…' : 'Mark as reviewed'}
          </button>
        )}
      </div>
    </form>
  )
}

function ConvertForm({ request, onReload }: { request: ServiceRequestDetailsResponse; onReload: () => void }) {
  const [value, setValue] = useState<JobFieldsValue>({
    tradeTypeId: request.tradeType.id,
    serviceCategoryId: request.serviceCategory.id,
    priority: request.priority,
    title: request.title,
    description: request.description,
    estimatedDurationMinutes: DEFAULT_ESTIMATE_MINUTES,
  })
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<{ message: string; conflict: boolean } | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    try {
      const workOrder = await convertServiceRequest(request.id, value)
      navigate({ page: 'workOrder', id: workOrder.id })
    } catch (caught) {
      setError({ message: toErrorMessage(caught), conflict: isConflictError(caught) })
      setSaving(false)
    }
  }

  return (
    <form onSubmit={handleSubmit}>
      <p className="step-context">
        Correct anything that needs it. Changes are saved on the work order only; the original request stays as received.
      </p>
      <JobFields
        idPrefix="convert"
        value={value}
        onChange={setValue}
        current={{ tradeType: request.tradeType, serviceCategory: request.serviceCategory }}
      />
      <ErrorMessage message={error?.message ?? null} />
      <div className="actions">
        {error?.conflict ? (
          <button type="button" className="button button-secondary" onClick={onReload}>
            Reload request
          </button>
        ) : (
          <button type="submit" className="button" disabled={saving || !isJobFieldsComplete(value)}>
            {saving ? 'Converting…' : 'Convert to work order'}
          </button>
        )}
      </div>
    </form>
  )
}
