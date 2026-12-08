import { useState } from 'react'
import type { FormEvent } from 'react'
import { cancelAppointment, editWorkOrder, getWorkOrder } from '../../api/workOrders.ts'
import type { WorkOrderResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { statusLabel } from '../../components/statusLabels.ts'
import { isConflictError, toErrorMessage } from '../../components/toErrorMessage.ts'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { formatDuration, formatNzDate, formatNzDateTime, formatNzTimeRange } from '../../utils/newZealandTime.ts'
import { JobFields } from './JobFields.tsx'
import { isJobFieldsComplete, jobFieldsOf } from './jobFields.ts'
import type { JobFieldsValue } from './jobFields.ts'
import { SchedulePanel } from './SchedulePanel.tsx'
import { WorkDoneSection } from './WorkDoneSection.tsx'
import { workOrderActions, workOrderStatusNote } from './workOrderActions.ts'

const CANCEL_REASON_MAX_LENGTH = 500

type Panel = 'none' | 'edit' | 'schedule' | 'reschedule' | 'cancel' | 'cancelAndEdit'

/** A work order: its job, customer, original request, appointment and history, with the actions its status allows. */
export function WorkOrderPage({ id }: { id: string }) {
  const { state, reload, setData } = useApiData((signal) => getWorkOrder(id, signal), id)

  return (
    <main>
      <p className="breadcrumb">
        <Link route={{ page: 'workOrders', status: null }}>← Work orders</Link>
      </p>
      <LoadingView state={state} onRetry={reload} loadingText="Loading work order…">
        {(workOrder) => <WorkOrderDetails workOrder={workOrder} onChanged={setData} onReload={reload} />}
      </LoadingView>
    </main>
  )
}

interface WorkOrderDetailsProps {
  workOrder: WorkOrderResponse
  onChanged: (workOrder: WorkOrderResponse) => void
  onReload: () => void
}

function WorkOrderDetails({ workOrder, onChanged, onReload }: WorkOrderDetailsProps) {
  const [panel, setPanel] = useState<Panel>('none')
  const actions = workOrderActions(workOrder.status, workOrder.completedAppointments.length > 0)
  const appointment = workOrder.appointment
  const statusNote = workOrderStatusNote(workOrder.status)
  const lastVisit = workOrder.completedAppointments[0]

  /** Shows the updated work order an action returned, and closes the panel (or opens the next one). */
  function applyUpdate(updated: WorkOrderResponse, nextPanel: Panel = 'none') {
    onChanged(updated)
    setPanel(nextPanel)
  }

  return (
    <>
      <header className="page-header">
        <h1>
          {workOrder.referenceNumber} <StatusBadge value={workOrder.status} />
        </h1>
        <p className="page-subtitle">{workOrder.title}</p>
      </header>

      {statusNote && (
        <p className="notice" role="status">
          {statusNote}
        </p>
      )}

      <div className="detail-grid">
        <section className="card" aria-labelledby="wo-job-heading">
          <div className="review-section-header">
            <h2 id="wo-job-heading">Job</h2>
            {actions.edit && panel !== 'edit' && (
              <button type="button" className="link-button" onClick={() => setPanel('edit')}>
                Edit
              </button>
            )}
          </div>
          {panel === 'edit' ? (
            <EditForm workOrder={workOrder} onSaved={(updated) => applyUpdate(updated)} onClose={() => setPanel('none')} onReload={onReload} />
          ) : (
            <dl className="review-list">
              <dt>Trade</dt>
              <dd>
                {workOrder.tradeType.name} · {workOrder.serviceCategory.name}
              </dd>
              <dt>Priority</dt>
              <dd>
                <StatusBadge value={workOrder.priority} />
              </dd>
              <dt>Estimate</dt>
              <dd>{formatDuration(workOrder.estimatedDurationMinutes)}</dd>
              <dt>Description</dt>
              <dd className="preserve-lines">{workOrder.description}</dd>
              <dt>Created</dt>
              <dd>
                {formatNzDateTime(workOrder.createdAtUtc)} by {workOrder.createdByName}
              </dd>
            </dl>
          )}
        </section>

        <section className="card" aria-labelledby="wo-customer-heading">
          <h2 id="wo-customer-heading">Customer and property</h2>
          <dl className="review-list">
            <dt>Customer</dt>
            <dd>{workOrder.customer.name}</dd>
            <dt>Contact</dt>
            <dd>{[workOrder.customer.phone, workOrder.customer.email].filter(Boolean).join(' · ') || 'None recorded'}</dd>
            <dt>Address</dt>
            <dd>{workOrder.property.address}</dd>
            {workOrder.property.accessNotes && (
              <>
                <dt>Access notes</dt>
                <dd className="preserve-lines">{workOrder.property.accessNotes}</dd>
              </>
            )}
            <dt>Original request</dt>
            <dd>
              <Link route={{ page: 'request', id: workOrder.serviceRequestId }}>{workOrder.serviceRequestReferenceNumber}</Link>{' '}
              <span className="cell-detail">(as received; never changed)</span>
            </dd>
          </dl>
        </section>
      </div>

      <section className="card section" aria-labelledby="wo-appointment-heading">
        <h2 id="wo-appointment-heading">Appointment</h2>

        {appointment ? (
          <dl className="review-list">
            <dt>Technician</dt>
            <dd>{appointment.technicianName}</dd>
            <dt>When</dt>
            <dd>
              {formatNzDate(appointment.startUtc)}, {formatNzTimeRange(appointment.startUtc, appointment.endUtc)} (
              {formatDuration(appointment.durationMinutes)})
            </dd>
            <dt>Booked</dt>
            <dd>
              {formatNzDateTime(appointment.createdAtUtc)} by {appointment.createdByName}
            </dd>
          </dl>
        ) : workOrder.status === 'OnHold' && lastVisit ? (
          <p className="status-text">
            No visit scheduled. The last visit needed another visit{lastVisit.outcomeReason ? `: ${lastVisit.outcomeReason}` : '.'}
          </p>
        ) : workOrder.status === 'Completed' ? (
          <p className="status-text">No further visits.</p>
        ) : (
          <p className="status-text">Not scheduled yet.</p>
        )}

        {panel !== 'schedule' && panel !== 'reschedule' && panel !== 'cancel' && panel !== 'cancelAndEdit' && (
          <div className="actions">
            {actions.schedule && (
              <button type="button" className="button" onClick={() => setPanel('schedule')}>
                {workOrder.status === 'OnHold' ? 'Schedule another visit' : 'Schedule'}
              </button>
            )}
            {actions.reschedule && (
              <button type="button" className="button" onClick={() => setPanel('reschedule')}>
                Reschedule or reassign
              </button>
            )}
            {actions.cancelAppointment && (
              <button type="button" className="button button-secondary" onClick={() => setPanel('cancel')}>
                Cancel appointment
              </button>
            )}
            {actions.cancelAndEdit && (
              <button type="button" className="button button-secondary" onClick={() => setPanel('cancelAndEdit')}>
                Cancel appointment and edit
              </button>
            )}
          </div>
        )}

        {(panel === 'schedule' || panel === 'reschedule') && (
          <SchedulePanel workOrder={workOrder} mode={panel} onScheduled={(updated) => applyUpdate(updated)} onCancel={() => setPanel('none')} />
        )}

        {(panel === 'cancel' || panel === 'cancelAndEdit') && (
          <CancelForm
            workOrder={workOrder}
            thenEdit={panel === 'cancelAndEdit'}
            // After "Cancel appointment and edit", the now-Draft work order opens straight into its edit form.
            onCancelled={(updated, thenEdit) => applyUpdate(updated, thenEdit ? 'edit' : 'none')}
            onClose={() => setPanel('none')}
            onReload={onReload}
          />
        )}
      </section>

      {workOrder.completedAppointments.length > 0 && (
        <section className="card section" aria-labelledby="wo-visits-heading">
          <h2 id="wo-visits-heading">Visits</h2>
          <ul className="history-list">
            {workOrder.completedAppointments.map((visit) => (
              <li key={visit.id}>
                <strong>{visit.technicianName}</strong> · {formatNzDate(visit.startUtc)}, {formatNzTimeRange(visit.startUtc, visit.endUtc)}{' '}
                {visit.outcome && <StatusBadge value={visit.outcome} />}
                {visit.outcomeReason && <span className="cell-detail preserve-lines">Reason: {visit.outcomeReason}</span>}
                {visit.completedAtUtc && (
                  <span className="cell-detail">
                    Recorded {formatNzDateTime(visit.completedAtUtc)} by {visit.completedByName}
                  </span>
                )}
              </li>
            ))}
          </ul>
        </section>
      )}

      <WorkDoneSection workOrder={workOrder} />

      <section className="card section" aria-labelledby="wo-history-heading">
        <h2 id="wo-history-heading">History</h2>
        <ol className="history-list">
          {workOrder.statusHistory.map((change) => (
            <li key={`${change.changedAtUtc}-${change.toStatus}`}>
              <strong>
                {change.fromStatus
                  ? `${statusLabel(change.fromStatus)} → ${statusLabel(change.toStatus)}`
                  : `Created as ${statusLabel(change.toStatus)}`}
              </strong>
              {' · '}
              {formatNzDateTime(change.changedAtUtc)} by {change.changedByName}
              {change.note && <span className="cell-detail preserve-lines">{change.note}</span>}
            </li>
          ))}
        </ol>
        {workOrder.cancelledAppointments.length > 0 && (
          <>
            <h3>Cancelled appointments</h3>
            <ul className="history-list">
              {workOrder.cancelledAppointments.map((cancelled) => (
                <li key={cancelled.id}>
                  {cancelled.technicianName} · {formatNzDate(cancelled.startUtc)}, {formatNzTimeRange(cancelled.startUtc, cancelled.endUtc)}
                  <span className="cell-detail">
                    Cancelled {cancelled.cancelledAtUtc && formatNzDateTime(cancelled.cancelledAtUtc)} by {cancelled.cancelledByName}:{' '}
                    {cancelled.cancellationReason}
                  </span>
                </li>
              ))}
            </ul>
          </>
        )}
      </section>
    </>
  )
}

function EditForm({
  workOrder,
  onSaved,
  onClose,
  onReload,
}: {
  workOrder: WorkOrderResponse
  onSaved: (workOrder: WorkOrderResponse) => void
  onClose: () => void
  onReload: () => void
}) {
  const [value, setValue] = useState<JobFieldsValue>(() => jobFieldsOf(workOrder))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<{ message: string; stale: boolean } | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    try {
      onSaved(await editWorkOrder(workOrder.id, { ...value, rowVersion: workOrder.rowVersion }))
    } catch (caught) {
      setError({ message: toErrorMessage(caught), stale: isConflictError(caught) })
      setSaving(false)
    }
  }

  return (
    <form onSubmit={handleSubmit}>
      <JobFields idPrefix="edit" value={value} onChange={setValue} current={{ tradeType: workOrder.tradeType, serviceCategory: workOrder.serviceCategory }} />
      <ErrorMessage message={error?.message ?? null} />
      <div className="actions">
        {error?.stale ? (
          <button type="button" className="button" onClick={onReload}>
            Reload the latest version
          </button>
        ) : (
          <button type="submit" className="button" disabled={saving || !isJobFieldsComplete(value)}>
            {saving ? 'Saving…' : 'Save changes'}
          </button>
        )}
        <button type="button" className="button button-secondary" onClick={onClose} disabled={saving}>
          Cancel
        </button>
      </div>
    </form>
  )
}

function CancelForm({
  workOrder,
  thenEdit,
  onCancelled,
  onClose,
  onReload,
}: {
  workOrder: WorkOrderResponse
  thenEdit: boolean
  onCancelled: (workOrder: WorkOrderResponse, thenEdit: boolean) => void
  onClose: () => void
  onReload: () => void
}) {
  const [reason, setReason] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<{ message: string; conflict: boolean } | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    try {
      onCancelled(await cancelAppointment(workOrder.id, reason.trim()), thenEdit)
    } catch (caught) {
      setError({ message: toErrorMessage(caught), conflict: isConflictError(caught) })
      setSaving(false)
    }
  }

  return (
    <form onSubmit={handleSubmit} className="schedule-panel">
      <p className="step-context">
        {thenEdit
          ? 'The appointment is cancelled and the work order returns to Draft, so you can edit it and schedule it again.'
          : 'The work order returns to Draft so it can be scheduled again.'}
      </p>
      <FormField id="cancel-reason" label="Reason" hint={`Required. ${reason.length} / ${CANCEL_REASON_MAX_LENGTH}`}>
        <textarea
          id="cancel-reason"
          value={reason}
          rows={2}
          maxLength={CANCEL_REASON_MAX_LENGTH}
          onChange={(event) => setReason(event.target.value)}
          aria-describedby="cancel-reason-hint"
          required
        />
      </FormField>
      <ErrorMessage message={error?.message ?? null} />
      <div className="actions">
        {error?.conflict ? (
          <button type="button" className="button" onClick={onReload}>
            Reload work order
          </button>
        ) : (
          <button type="submit" className="button" disabled={saving || reason.trim() === ''}>
            {saving ? 'Cancelling…' : thenEdit ? 'Cancel appointment and edit' : 'Cancel appointment'}
          </button>
        )}
        <button type="button" className="button button-secondary" onClick={onClose} disabled={saving}>
          Keep appointment
        </button>
      </div>
    </form>
  )
}
