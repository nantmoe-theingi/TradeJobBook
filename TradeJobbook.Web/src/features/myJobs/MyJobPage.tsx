import { useState } from 'react'
import type { FormEvent } from 'react'
import { addLabour, completeJob, getMyJob, markNeedsAnotherVisit, startJob } from '../../api/myJobs.ts'
import type { MyJobDetailsResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { formatNzDate, formatNzDateTime, formatNzTimeRange } from '../../utils/newZealandTime.ts'
import { telHref } from './jobDays.ts'
import { LabourSection, MaterialsSection, NotesSection, PhotosSection } from './JobRecordSections.tsx'
import { suggestedLabour, technicianJobActions } from './jobWork.ts'
import { useJobAction } from './useJobAction.ts'

/**
 * One of the technician's visits: when, where, who to call and what to do, and the work on it: start the job, record
 * labour, materials, notes and photos, and complete it or mark it as needing another visit. A completed visit is
 * read-only.
 */
export function MyJobPage({ id }: { id: string }) {
  const { state, reload, setData } = useApiData((signal) => getMyJob(id, signal), id)

  return (
    <main className="my-jobs">
      <p className="breadcrumb">
        <Link route={{ page: 'myJobs', from: null }}>← My jobs</Link>
      </p>
      <LoadingView state={state} onRetry={reload} loadingText="Loading job…">
        {(job) => <JobView job={job} onUpdated={setData} onReload={reload} />}
      </LoadingView>
    </main>
  )
}

interface JobViewProps {
  job: MyJobDetailsResponse
  onUpdated: (job: MyJobDetailsResponse) => void
  onReload: () => void
}

function JobView({ job, onUpdated, onReload }: JobViewProps) {
  const actions = technicianJobActions(job)

  return (
    <>
      <header className="page-header">
        <h1>{job.title}</h1>
        <p className="page-subtitle">
          {job.workOrderReferenceNumber} · {job.tradeTypeName} · {job.serviceCategoryName} <StatusBadge value={job.priority} />
        </p>
        <p>
          <StatusBadge value={job.workOrderStatus} />
          {job.outcome && (
            <>
              {' '}
              <StatusBadge value={job.outcome} />
            </>
          )}
        </p>
      </header>

      <StatusPanel job={job} actions={actions} onUpdated={onUpdated} onReload={onReload} />

      <section className="card job-detail section" aria-label="When">
        <p className="job-time">{formatNzTimeRange(job.startUtc, job.endUtc)}</p>
        <p>{formatNzDate(job.startUtc)}</p>
      </section>

      <section className="card job-detail section" aria-labelledby="job-where-heading">
        <h2 id="job-where-heading">Where</h2>
        <p className="cell-main">{job.propertyAddress}</p>
        {job.accessNotes && (
          <>
            <h3>Access notes</h3>
            <p className="preserve-lines">{job.accessNotes}</p>
          </>
        )}
      </section>

      <section className="card job-detail section" aria-labelledby="job-customer-heading">
        <h2 id="job-customer-heading">Customer</h2>
        <p className="cell-main">{job.customerName}</p>
        {job.customerPhone ? (
          <a className="button call-button" href={telHref(job.customerPhone)}>
            Call {job.customerPhone}
          </a>
        ) : (
          <p className="status-text">No phone number recorded.</p>
        )}
      </section>

      <section className="card job-detail section" aria-labelledby="job-what-heading">
        <h2 id="job-what-heading">The job</h2>
        <p className="preserve-lines">{job.description}</p>
      </section>

      <LabourSection job={job} canRecord={actions.record} onUpdated={onUpdated} />
      <MaterialsSection job={job} canRecord={actions.record} onUpdated={onUpdated} />
      <NotesSection job={job} canRecord={actions.record} onUpdated={onUpdated} />
      <PhotosSection job={job} canRecord={actions.record} onUpdated={onUpdated} />
    </>
  )
}

interface StatusPanelProps extends JobViewProps {
  actions: ReturnType<typeof technicianJobActions>
}

/** Where the job stands, and the next step: start, needs another visit, or complete. */
function StatusPanel({ job, actions, onUpdated, onReload }: StatusPanelProps) {
  const [finishing, setFinishing] = useState<'none' | 'needsAnotherVisit' | 'complete'>('none')
  const { busy, error, run } = useJobAction(onUpdated)

  if (job.appointmentStatus === 'Completed') {
    return (
      <section className="card section selected-summary" aria-label="Visit outcome">
        {job.outcome === 'JobCompleted' ? (
          <>
            <p className="cell-main">This job is completed.</p>
            {job.completionSummary && <p className="preserve-lines">{job.completionSummary}</p>}
          </>
        ) : (
          <>
            <p className="cell-main">This visit ended needing another visit.</p>
            {job.outcomeReason && <p className="preserve-lines">Reason: {job.outcomeReason}</p>}
          </>
        )}
        <p className="cell-detail">This visit is finished, so its details are read-only.</p>
      </section>
    )
  }

  return (
    <section className="card section" aria-label="Next step">
      {actions.availableFrom && (
        <p className="status-text">This job can be started from {formatNzDateTime(actions.availableFrom)}.</p>
      )}

      <ErrorMessage message={error?.message ?? null} />
      {error?.conflict && (
        <div className="actions">
          <button type="button" className="button button-secondary" onClick={onReload}>
            Reload
          </button>
        </div>
      )}

      {finishing === 'none' && (
        <div className="actions">
          {actions.start && (
            <button type="button" className="button button-large" disabled={busy} onClick={() => run(() => startJob(job.appointmentId))}>
              {busy ? 'Starting…' : 'Start job'}
            </button>
          )}
          {actions.complete && (
            <button type="button" className="button" onClick={() => setFinishing('complete')}>
              Complete job
            </button>
          )}
          {actions.needsAnotherVisit && (
            <button type="button" className="button button-secondary" onClick={() => setFinishing('needsAnotherVisit')}>
              Needs another visit
            </button>
          )}
        </div>
      )}

      {finishing !== 'none' && (
        <FinishForm
          job={job}
          kind={finishing}
          onUpdated={onUpdated}
          onClose={() => setFinishing('none')}
          offerLabour={job.workOrderStatus === 'InProgress'}
        />
      )}
    </section>
  )
}

interface FinishFormProps {
  job: MyJobDetailsResponse
  kind: 'needsAnotherVisit' | 'complete'
  onUpdated: (job: MyJobDetailsResponse) => void
  onClose: () => void
  /** Offer to record this visit's labour first (only once the job is in progress). */
  offerLabour: boolean
}

/** Completing (summary required) or marking "needs another visit" (reason required). */
function FinishForm({ job, kind, onUpdated, onClose, offerLabour }: FinishFormProps) {
  const [text, setText] = useState('')
  const { busy, error, run } = useJobAction(onUpdated)
  const suggestion = offerLabour ? suggestedLabour(job, job.labour) : null
  const completing = kind === 'complete'
  const missingLabour = completing && job.labour.length === 0

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const ok = await run(() => (completing ? completeJob(job.appointmentId, text.trim()) : markNeedsAnotherVisit(job.appointmentId, text.trim())))
    if (ok) onClose()
  }

  return (
    <form onSubmit={handleSubmit} aria-label={completing ? 'Complete job' : 'Needs another visit'}>
      {suggestion && (
        <div className="notice">
          <p>No labour is recorded for this visit yet.</p>
          <button
            type="button"
            className="button button-secondary"
            disabled={busy}
            onClick={() => run(() => addLabour(job.appointmentId, { start: suggestion.startUtc, end: suggestion.endUtc, note: null }))}
          >
            Add {formatNzTimeRange(suggestion.startUtc, suggestion.endUtc)} as labour
          </button>
          <p className="field-hint">Or add or adjust it in Labour below.</p>
        </div>
      )}

      {completing ? (
        <FormField id="finish-text" label="What was done" hint="Required. Up to 4,000 characters.">
          <textarea id="finish-text" rows={4} value={text} maxLength={4000} onChange={(e) => setText(e.target.value)} aria-describedby="finish-text-hint" required />
        </FormField>
      ) : (
        <FormField id="finish-text" label="Why another visit is needed" hint="Required, for example “No access” or “Part on order”.">
          <textarea id="finish-text" rows={3} value={text} maxLength={500} onChange={(e) => setText(e.target.value)} aria-describedby="finish-text-hint" required />
        </FormField>
      )}

      {missingLabour && <p className="status-text">Record at least one labour entry before completing the job.</p>}
      <ErrorMessage message={error?.message ?? null} />
      <div className="actions">
        <button type="submit" className="button" disabled={busy || !text.trim() || missingLabour}>
          {busy ? 'Saving…' : completing ? 'Complete job' : 'Confirm: needs another visit'}
        </button>
        <button type="button" className="button button-secondary" onClick={onClose} disabled={busy}>
          Back
        </button>
      </div>
    </form>
  )
}
