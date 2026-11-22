import { useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError } from '../../api/client.ts'
import type { ConflictingAppointment } from '../../api/client.ts'
import {
  addTimeOff,
  deactivateTechnician,
  getTechnician,
  issueTemporaryPassword,
  reactivateTechnician,
  removeTimeOff,
  setTechnicianSkills,
  setTechnicianWorkingHours,
  updateTechnician,
} from '../../api/technicians.ts'
import { listServiceCategories, listTradeTypes } from '../../api/tradeTypes.ts'
import type { Id, ServiceCategoryResponse, TechnicianResponse, TradeTypeResponse } from '../../api/types.ts'
import { ConflictList } from '../../components/ConflictList.tsx'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { TemporaryPasswordDialog } from '../../components/TemporaryPasswordDialog.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { newZealandToday } from '../../utils/newZealandDate.ts'
import { formatNzDateTime, nzWallClockToUtc, quarterHourTimes } from '../../utils/newZealandTime.ts'
import { setTradeSelected, toggleSkill, tradeSelection } from './skills.ts'
import { toWorkingDayRows, toWorkingHoursRequest } from './workingHours.ts'
import type { WorkingDayRow } from './workingHours.ts'

const TIME_OFF_REASON_MAX_LENGTH = 200

/** A failed save: the message, plus any booked appointments that blocked it. */
interface SaveError {
  message: string
  conflicts: ConflictingAppointment[]
}

function toSaveError(error: unknown): SaveError {
  return { message: toErrorMessage(error), conflicts: error instanceof ApiError ? error.conflictingAppointments : [] }
}

function SaveErrorView({ error }: { error: SaveError | null }) {
  if (!error) return null
  return (
    <>
      <ErrorMessage message={error.message} />
      <ConflictList conflicts={error.conflicts} />
    </>
  )
}

/** One technician's profile: details, skills, working hours, time off and account. */
export function TechnicianPage({ id }: { id: string }) {
  const { state, reload, setData } = useApiData((signal) => getTechnician(id, signal), id)

  return (
    <main>
      <p className="breadcrumb">
        <Link route={{ page: 'technicians' }}>← Technicians</Link>
      </p>
      <LoadingView state={state} onRetry={reload} loadingText="Loading technician…">
        {(technician) => (
          <>
            <header className="page-header">
              <h1>
                {technician.displayName} <StatusBadge value={technician.isActive ? 'Active' : 'Inactive'} />
              </h1>
              <p className="page-subtitle">{technician.email}</p>
            </header>
            <DetailsSection technician={technician} onSaved={setData} />
            <SkillsSection technician={technician} onSaved={setData} />
            <WorkingHoursSection technician={technician} onSaved={setData} />
            <TimeOffSection technician={technician} onSaved={setData} />
            <AccountSection technician={technician} onSaved={setData} />
          </>
        )}
      </LoadingView>
    </main>
  )
}

interface SectionProps {
  technician: TechnicianResponse
  onSaved: (technician: TechnicianResponse) => void
}

function DetailsSection({ technician, onSaved }: SectionProps) {
  const [displayName, setDisplayName] = useState(technician.displayName)
  const [phone, setPhone] = useState(technician.phone ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<SaveError | null>(null)
  const [saved, setSaved] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    setSaved(false)
    try {
      onSaved(await updateTechnician(technician.id, displayName.trim(), phone.trim() || null))
      setSaved(true)
    } catch (caught) {
      setError(toSaveError(caught))
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className="card section" onSubmit={handleSubmit} aria-labelledby="details-heading">
      <h2 id="details-heading">Details</h2>
      <div className="field-row">
        <FormField id="technician-name" label="Name">
          <input id="technician-name" value={displayName} maxLength={100} onChange={(e) => setDisplayName(e.target.value)} required />
        </FormField>
        <FormField id="technician-phone" label="Phone">
          <input id="technician-phone" type="tel" value={phone} maxLength={30} onChange={(e) => setPhone(e.target.value)} />
        </FormField>
      </div>
      <p className="field-hint">The email address ({technician.email}) is used to sign in and can&apos;t be changed here.</p>
      <SaveErrorView error={error} />
      <div className="actions">
        <button type="submit" className="button" disabled={saving || displayName.trim() === ''}>
          {saving ? 'Saving…' : 'Save details'}
        </button>
        {saved && <span className="status-text" role="status">Saved.</span>}
      </div>
    </form>
  )
}

interface TradeWithCategories {
  tradeType: TradeTypeResponse
  categories: ServiceCategoryResponse[]
}

async function loadCatalogue(signal: AbortSignal): Promise<TradeWithCategories[]> {
  const tradeTypes = await listTradeTypes(signal)
  return Promise.all(
    tradeTypes.map(async (tradeType) => ({ tradeType, categories: await listServiceCategories(tradeType.id, signal) })),
  )
}

function SkillsSection({ technician, onSaved }: SectionProps) {
  const catalogue = useApiData(loadCatalogue, 'catalogue')
  const [selected, setSelected] = useState<Set<Id>>(() => new Set(technician.serviceCategoryIds))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<SaveError | null>(null)
  const [saved, setSaved] = useState(false)

  async function save() {
    setSaving(true)
    setError(null)
    setSaved(false)
    try {
      const updated = await setTechnicianSkills(technician.id, [...selected])
      onSaved(updated)
      setSelected(new Set(updated.serviceCategoryIds))
      setSaved(true)
    } catch (caught) {
      setError(toSaveError(caught))
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="card section" aria-labelledby="skills-heading">
      <h2 id="skills-heading">Skills</h2>
      <p className="step-context">The service categories this technician is qualified for. Only qualified technicians can be booked.</p>
      <LoadingView state={catalogue.state} onRetry={catalogue.reload} loadingText="Loading categories…">
        {(trades) => {
          const activeIds = new Set(trades.flatMap((t) => t.categories.map((c) => c.id)))
          const keptInactive = [...selected].filter((id) => !activeIds.has(id)).length
          return (
            <>
              <div className="skills-grid">
                {trades.map(({ tradeType, categories }) => {
                  const ids = categories.map((c) => c.id)
                  const selection = tradeSelection(selected, ids)
                  return (
                    <fieldset key={tradeType.id} className="skills-trade">
                      <legend>{tradeType.name}</legend>
                      <label className="choice choice-all">
                        <input
                          type="checkbox"
                          checked={selection === 'all'}
                          ref={(input) => {
                            if (input) input.indeterminate = selection === 'some'
                          }}
                          onChange={() => setSelected(setTradeSelected(selected, ids, selection !== 'all'))}
                          disabled={ids.length === 0}
                        />
                        Select all {tradeType.name.toLowerCase()}
                      </label>
                      {categories.map((category) => (
                        <label key={category.id} className="choice">
                          <input type="checkbox" checked={selected.has(category.id)} onChange={() => setSelected(toggleSkill(selected, category.id))} />
                          {category.name}
                        </label>
                      ))}
                    </fieldset>
                  )
                })}
              </div>
              {keptInactive > 0 && (
                <p className="field-hint">
                  {keptInactive} skill{keptInactive === 1 ? ' is' : 's are'} in a category that is no longer active and will be kept.
                </p>
              )}
            </>
          )
        }}
      </LoadingView>
      <SaveErrorView error={error} />
      <div className="actions">
        <button type="button" className="button" onClick={save} disabled={saving || catalogue.state.status !== 'done'}>
          {saving ? 'Saving…' : 'Save skills'}
        </button>
        {saved && <span className="status-text" role="status">Saved.</span>}
      </div>
    </section>
  )
}

function WorkingHoursSection({ technician, onSaved }: SectionProps) {
  const [rows, setRows] = useState<WorkingDayRow[]>(() => toWorkingDayRows(technician.workingHours))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<SaveError | null>(null)
  const [saved, setSaved] = useState(false)
  const times = quarterHourTimes()

  const updateRow = (index: number, changes: Partial<WorkingDayRow>) =>
    setRows(rows.map((row, i) => (i === index ? { ...row, ...changes } : row)))

  async function save() {
    setError(null)
    setSaved(false)
    const request = toWorkingHoursRequest(rows)
    if ('errors' in request) {
      setError({ message: request.errors.join(' '), conflicts: [] })
      return
    }
    setSaving(true)
    try {
      const updated = await setTechnicianWorkingHours(technician.id, request.days)
      onSaved(updated)
      setRows(toWorkingDayRows(updated.workingHours))
      setSaved(true)
    } catch (caught) {
      setError(toSaveError(caught))
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="card section" aria-labelledby="hours-heading">
      <h2 id="hours-heading">Working hours</h2>
      <p className="step-context">New Zealand time. Technicians can only be booked for appointments entirely within these hours.</p>
      <div className="hours-list">
        {rows.map((row, index) => (
          <div key={row.dayOfWeek} className="hours-row">
            <label className="choice hours-day">
              <input type="checkbox" checked={row.working} onChange={(e) => updateRow(index, { working: e.target.checked })} />
              {row.dayOfWeek}
            </label>
            {row.working ? (
              <>
                <select aria-label={`${row.dayOfWeek} start`} value={row.startTime} onChange={(e) => updateRow(index, { startTime: e.target.value })}>
                  {times.map((t) => (
                    <option key={t} value={t}>
                      {t}
                    </option>
                  ))}
                </select>
                <span aria-hidden="true">to</span>
                <select aria-label={`${row.dayOfWeek} end`} value={row.endTime} onChange={(e) => updateRow(index, { endTime: e.target.value })}>
                  {times.map((t) => (
                    <option key={t} value={t}>
                      {t}
                    </option>
                  ))}
                </select>
              </>
            ) : (
              <span className="status-text">Day off</span>
            )}
          </div>
        ))}
      </div>
      <SaveErrorView error={error} />
      <div className="actions">
        <button type="button" className="button" onClick={save} disabled={saving}>
          {saving ? 'Saving…' : 'Save working hours'}
        </button>
        {saved && <span className="status-text" role="status">Saved.</span>}
      </div>
    </section>
  )
}

function TimeOffSection({ technician, onSaved }: SectionProps) {
  const today = newZealandToday()
  const [startDate, setStartDate] = useState(today)
  const [startTime, setStartTime] = useState('08:00')
  const [endDate, setEndDate] = useState(today)
  const [endTime, setEndTime] = useState('17:00')
  const [reason, setReason] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<SaveError | null>(null)
  const times = quarterHourTimes()

  async function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await addTimeOff(technician.id, nzWallClockToUtc(startDate, startTime), nzWallClockToUtc(endDate, endTime), reason.trim())
      setReason('')
      // Refresh the list without reloading the page, so unsaved edits in other sections are kept.
      onSaved(await getTechnician(technician.id))
    } catch (caught) {
      setError(toSaveError(caught))
    } finally {
      setBusy(false)
    }
  }

  async function remove(timeOffId: Id) {
    setBusy(true)
    setError(null)
    try {
      await removeTimeOff(technician.id, timeOffId)
      onSaved(await getTechnician(technician.id))
    } catch (caught) {
      setError(toSaveError(caught))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="card section" aria-labelledby="time-off-heading">
      <h2 id="time-off-heading">Time off</h2>
      {technician.timeOff.length === 0 ? (
        <p className="status-text">No upcoming time off.</p>
      ) : (
        <ul className="history-list">
          {technician.timeOff.map((entry) => (
            <li key={entry.id} className="time-off-item">
              <span>
                {formatNzDateTime(entry.startUtc)} – {formatNzDateTime(entry.endUtc)}
                <span className="cell-detail">{entry.reason}</span>
              </span>
              <button type="button" className="link-button" onClick={() => remove(entry.id)} disabled={busy}>
                Remove
              </button>
            </li>
          ))}
        </ul>
      )}

      <form onSubmit={add} aria-label="Add time off">
        <h3>Add time off</h3>
        <div className="field-row">
          <FormField id="time-off-start-date" label="From">
            <input id="time-off-start-date" type="date" value={startDate} min={today} onChange={(e) => setStartDate(e.target.value)} required />
          </FormField>
          <FormField id="time-off-start-time" label="Time">
            <select id="time-off-start-time" value={startTime} onChange={(e) => setStartTime(e.target.value)}>
              {times.map((t) => (
                <option key={t} value={t}>
                  {t}
                </option>
              ))}
            </select>
          </FormField>
          <FormField id="time-off-end-date" label="Until">
            <input id="time-off-end-date" type="date" value={endDate} min={startDate} onChange={(e) => setEndDate(e.target.value)} required />
          </FormField>
          <FormField id="time-off-end-time" label="Time">
            <select id="time-off-end-time" value={endTime} onChange={(e) => setEndTime(e.target.value)}>
              {times.map((t) => (
                <option key={t} value={t}>
                  {t}
                </option>
              ))}
            </select>
          </FormField>
        </div>
        <FormField id="time-off-reason" label="Reason" hint={`Visible to the office only. ${reason.length} / ${TIME_OFF_REASON_MAX_LENGTH}`}>
          <input
            id="time-off-reason"
            value={reason}
            maxLength={TIME_OFF_REASON_MAX_LENGTH}
            onChange={(e) => setReason(e.target.value)}
            aria-describedby="time-off-reason-hint"
            required
          />
        </FormField>
        <SaveErrorView error={error} />
        <div className="actions">
          <button type="submit" className="button" disabled={busy || reason.trim() === ''}>
            {busy ? 'Saving…' : 'Add time off'}
          </button>
        </div>
      </form>
    </section>
  )
}

function AccountSection({ technician, onSaved }: SectionProps) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<SaveError | null>(null)
  // Held only while the dialog is open; cleared as soon as it closes.
  const [password, setPassword] = useState<string | null>(null)

  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError(null)
    try {
      await action()
    } catch (caught) {
      setError(toSaveError(caught))
    } finally {
      setBusy(false)
    }
  }

  const deactivate = () => {
    if (window.confirm(`Deactivate ${technician.displayName}? They won't be able to sign in or be booked.`)) {
      void run(async () => onSaved(await deactivateTechnician(technician.id)))
    }
  }

  const reactivate = () => void run(async () => onSaved(await reactivateTechnician(technician.id)))

  const issuePassword = () => {
    if (window.confirm(`Issue a new temporary password for ${technician.displayName}? Their current password stops working.`)) {
      void run(async () => setPassword(await issueTemporaryPassword(technician.id)))
    }
  }

  return (
    <section className="card section" aria-labelledby="account-heading">
      <h2 id="account-heading">Account</h2>
      {technician.isActive ? (
        <p className="step-context">
          Active since {formatNzDateTime(technician.createdAtUtc)}. If they forget their password or are locked out, issue a new
          temporary password; it also signs them out everywhere within five minutes.
        </p>
      ) : (
        <p className="step-context">Inactive: they can&apos;t sign in or be booked. Reactivating lets them sign in with their existing password.</p>
      )}
      <SaveErrorView error={error} />
      <div className="actions">
        {technician.isActive ? (
          <>
            <button type="button" className="button button-secondary" onClick={issuePassword} disabled={busy}>
              Issue new temporary password
            </button>
            <button type="button" className="button button-secondary" onClick={deactivate} disabled={busy}>
              Deactivate
            </button>
          </>
        ) : (
          <button type="button" className="button" onClick={reactivate} disabled={busy}>
            Reactivate
          </button>
        )}
      </div>
      {password && (
        <TemporaryPasswordDialog technicianName={technician.displayName} email={technician.email} password={password} onClose={() => setPassword(null)} />
      )}
    </section>
  )
}
