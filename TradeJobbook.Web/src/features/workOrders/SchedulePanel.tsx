import { useState } from 'react'
import type { FormEvent } from 'react'
import { getTechnicianOptions, rescheduleAppointment, scheduleAppointment } from '../../api/workOrders.ts'
import type { Id, TechnicianOptionsResponse, WorkOrderResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { newZealandToday } from '../../utils/newZealandDate.ts'
import {
  addDays,
  durationOptions,
  formatDuration,
  formatNzDate,
  formatNzTimeRange,
  nzDateOf,
  nzTimeOf,
  nzWallClockToUtc,
  quarterHourTimes,
} from '../../utils/newZealandTime.ts'
import { describeUnavailable } from './workOrderActions.ts'

const REASON_MAX_LENGTH = 500

interface SchedulePanelProps {
  workOrder: WorkOrderResponse
  /** Schedule a Draft work order, or move an existing appointment to a new time and/or technician. */
  mode: 'schedule' | 'reschedule'
  onScheduled: (workOrder: WorkOrderResponse) => void
  onCancel?: () => void
}

/**
 * Choose a New Zealand date, start time and duration, see which technicians are available (and why the others
 * aren't), then book one. The API checks every rule again when booking.
 */
export function SchedulePanel({ workOrder, mode, onScheduled, onCancel }: SchedulePanelProps) {
  const current = workOrder.appointment
  const [date, setDate] = useState(current ? nzDateOf(current.startUtc) : addDays(newZealandToday(), 1))
  const [time, setTime] = useState(current ? nzTimeOf(current.startUtc) : '09:00')
  const [duration, setDuration] = useState(current?.durationMinutes ?? workOrder.estimatedDurationMinutes)
  const [reason, setReason] = useState('')
  const [options, setOptions] = useState<TechnicianOptionsResponse | null>(null)
  const [selected, setSelected] = useState<Id | null>(null)
  const [busy, setBusy] = useState<'checking' | 'booking' | null>(null)
  const [error, setError] = useState<string | null>(null)

  // Any change to the slot means the availability shown is out of date.
  function changeSlot(update: () => void) {
    update()
    setOptions(null)
    setSelected(null)
  }

  async function checkAvailability(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy('checking')
    setError(null)
    try {
      const result = await getTechnicianOptions(workOrder.id, nzWallClockToUtc(date, time), duration)
      setOptions(result)
      const stillAvailable = result.technicians.find((t) => t.isAvailable && t.technicianId === current?.technicianId)
      setSelected(stillAvailable?.technicianId ?? null)
    } catch (caught) {
      setError(toErrorMessage(caught))
    } finally {
      setBusy(null)
    }
  }

  async function book() {
    if (!options || !selected) return
    setBusy('booking')
    setError(null)
    try {
      const request = { technicianId: selected, start: options.startUtc, durationMinutes: options.durationMinutes }
      onScheduled(
        mode === 'schedule'
          ? await scheduleAppointment(workOrder.id, request)
          : await rescheduleAppointment(workOrder.id, { ...request, reason: reason.trim() || undefined }),
      )
    } catch (caught) {
      // Most likely someone booked the technician in the meantime: show the message and fresh availability.
      setError(toErrorMessage(caught))
      setOptions(null)
      setSelected(null)
      setBusy(null)
    }
  }

  const selectedName = options?.technicians.find((t) => t.technicianId === selected)?.displayName

  return (
    <div className="schedule-panel">
      <form onSubmit={checkAvailability}>
        <div className="field-row">
          <FormField id="slot-date" label="Date">
            <input id="slot-date" type="date" value={date} min={newZealandToday()} onChange={(e) => changeSlot(() => setDate(e.target.value))} required />
          </FormField>
          <FormField id="slot-time" label="Start time">
            <select id="slot-time" value={time} onChange={(e) => changeSlot(() => setTime(e.target.value))}>
              {quarterHourTimes().map((t) => (
                <option key={t} value={t}>
                  {t}
                </option>
              ))}
            </select>
          </FormField>
          <FormField id="slot-duration" label="Duration">
            <select id="slot-duration" value={duration} onChange={(e) => changeSlot(() => setDuration(Number(e.target.value)))}>
              {durationOptions().map((minutes) => (
                <option key={minutes} value={minutes}>
                  {formatDuration(minutes)}
                </option>
              ))}
            </select>
          </FormField>
        </div>
        <p className="field-hint">New Zealand time. The work order&apos;s estimate is {formatDuration(workOrder.estimatedDurationMinutes)}.</p>
        <div className="actions">
          <button type="submit" className="button button-secondary" disabled={busy !== null || date === ''}>
            {busy === 'checking' ? 'Checking…' : 'Check availability'}
          </button>
          {onCancel && (
            <button type="button" className="link-button" onClick={onCancel} disabled={busy !== null}>
              Close
            </button>
          )}
        </div>
      </form>

      <ErrorMessage message={error} />

      {options && (
        <fieldset className="technician-options">
          <legend>
            Technicians for {formatNzDate(options.startUtc)}, {formatNzTimeRange(options.startUtc, options.endUtc)}
          </legend>
          {options.technicians.length === 0 && <p className="status-text">There are no technicians yet. Add them under Technicians.</p>}
          {options.technicians.map((technician) => (
            <label key={technician.technicianId} className={`option-row${technician.isAvailable ? '' : ' option-unavailable'}`}>
              <input
                type="radio"
                name="slot-technician"
                value={technician.technicianId}
                checked={selected === technician.technicianId}
                disabled={!technician.isAvailable}
                onChange={() => setSelected(technician.technicianId)}
              />
              <span>
                <span className="cell-main">{technician.displayName}</span>
                <span className="cell-detail">
                  {technician.isAvailable ? 'Available' : describeUnavailable(technician.unavailableReasons)}
                </span>
              </span>
            </label>
          ))}

          {mode === 'reschedule' && (
            <FormField id="slot-reason" label="Reason for the change (optional)" hint={`Recorded on the old appointment. ${reason.length} / ${REASON_MAX_LENGTH}`}>
              <input id="slot-reason" value={reason} maxLength={REASON_MAX_LENGTH} onChange={(e) => setReason(e.target.value)} aria-describedby="slot-reason-hint" />
            </FormField>
          )}

          <div className="actions">
            <button type="button" className="button" disabled={!selected || busy !== null} onClick={book}>
              {busy === 'booking'
                ? 'Saving…'
                : selectedName
                  ? `${mode === 'schedule' ? 'Book' : 'Move to'} ${selectedName}`
                  : 'Choose an available technician'}
            </button>
          </div>
        </fieldset>
      )}
    </div>
  )
}
