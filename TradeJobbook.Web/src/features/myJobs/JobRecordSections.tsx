import { useState } from 'react'
import type { FormEvent } from 'react'
import {
  addLabour,
  addMaterial,
  addNote,
  changeLabour,
  changeMaterial,
  changePhotoCaption,
  deleteLabour,
  deleteMaterial,
  deletePhoto,
  myJobPhotoUrl,
  uploadPhotos,
} from '../../api/myJobs.ts'
import type { LabourRecordResponse, MaterialRecordResponse, MyJobDetailsResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { isDisplayablePhoto } from '../../components/photoFiles.ts'
import { newZealandToday } from '../../utils/newZealandDate.ts'
import { formatDuration, formatNzDate, formatNzDateTime, formatNzTimeRange, nzDateOf, nzTimeOf, nzWallClockToUtc } from '../../utils/newZealandTime.ts'
import { totalLabourMinutes } from './jobWork.ts'
import { useJobAction } from './useJobAction.ts'

interface SectionProps {
  job: MyJobDetailsResponse
  /** False on a completed visit, or before the job is started: the section is read-only. */
  canRecord: boolean
  onUpdated: (job: MyJobDetailsResponse) => void
}

const MAX_PHOTOS_PER_UPLOAD = 10
const MAX_PHOTOS_PER_JOB = 20

// ---- Labour ---------------------------------------------------------------------------------------------------

export function LabourSection({ job, canRecord, onUpdated }: SectionProps) {
  const [editing, setEditing] = useState<string | null>(null)
  const { busy, error, run } = useJobAction(onUpdated)

  return (
    <section className="card job-detail section" aria-labelledby="labour-heading">
      <h2 id="labour-heading">Labour · {formatDuration(totalLabourMinutes(job.labour))}</h2>
      {job.labour.length === 0 && <p className="status-text">No labour recorded yet.</p>}
      <ul className="record-list">
        {job.labour.map((entry) =>
          editing === entry.id ? (
            <li key={entry.id}>
              <LabourForm
                initial={entry}
                submitLabel="Save"
                onSubmit={(input) => run(() => changeLabour(job.appointmentId, entry.id, input)).then((ok) => ok && setEditing(null))}
                onCancel={() => setEditing(null)}
                busy={busy}
              />
            </li>
          ) : (
            <li key={entry.id}>
              <span className="cell-main">
                {formatNzDate(entry.startUtc)}, {formatNzTimeRange(entry.startUtc, entry.endUtc)}
              </span>
              <span className="cell-detail">
                {entry.recordedByName}
                {entry.note && ` · ${entry.note}`}
              </span>
              {canRecord && entry.isOwn && (
                <span className="record-actions">
                  <button type="button" className="link-button" onClick={() => setEditing(entry.id)} disabled={busy}>
                    Edit
                  </button>
                  <button
                    type="button"
                    className="link-button"
                    disabled={busy}
                    onClick={() => window.confirm('Delete this labour entry?') && run(() => deleteLabour(job.appointmentId, entry.id))}
                  >
                    Delete
                  </button>
                </span>
              )}
            </li>
          ),
        )}
      </ul>
      <ErrorMessage message={error?.message ?? null} />
      {canRecord && editing === null && (
        <LabourForm submitLabel="Add labour" onSubmit={(input) => run(() => addLabour(job.appointmentId, input))} busy={busy} />
      )}
    </section>
  )
}

interface LabourFormProps {
  initial?: LabourRecordResponse
  submitLabel: string
  onSubmit: (input: { start: string; end: string; note: string | null }) => Promise<unknown>
  onCancel?: () => void
  busy: boolean
}

/** Date and start and end times in New Zealand time; sent to the API in UTC. */
function LabourForm({ initial, submitLabel, onSubmit, onCancel, busy }: LabourFormProps) {
  const prefix = initial ? `labour-${initial.id}` : 'labour-new'
  const [date, setDate] = useState(initial ? nzDateOf(initial.startUtc) : newZealandToday())
  const [start, setStart] = useState(initial ? nzTimeOf(initial.startUtc) : '')
  const [end, setEnd] = useState(initial ? nzTimeOf(initial.endUtc) : '')
  const [note, setNote] = useState(initial?.note ?? '')

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await onSubmit({ start: nzWallClockToUtc(date, start), end: nzWallClockToUtc(date, end), note: note.trim() || null })
    if (!initial) {
      setStart('')
      setEnd('')
      setNote('')
    }
  }

  return (
    <form onSubmit={handleSubmit} className="record-form" aria-label={submitLabel}>
      <div className="field-row">
        <FormField id={`${prefix}-date`} label="Date">
          <input id={`${prefix}-date`} type="date" value={date} onChange={(e) => setDate(e.target.value)} required />
        </FormField>
        <FormField id={`${prefix}-start`} label="From">
          <input id={`${prefix}-start`} type="time" value={start} onChange={(e) => setStart(e.target.value)} required />
        </FormField>
        <FormField id={`${prefix}-end`} label="To">
          <input id={`${prefix}-end`} type="time" value={end} onChange={(e) => setEnd(e.target.value)} required />
        </FormField>
      </div>
      <FormField id={`${prefix}-note`} label="Note (optional)">
        <input id={`${prefix}-note`} value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
      </FormField>
      <div className="actions">
        <button type="submit" className="button" disabled={busy || !date || !start || !end}>
          {busy ? 'Saving…' : submitLabel}
        </button>
        {onCancel && (
          <button type="button" className="button button-secondary" onClick={onCancel} disabled={busy}>
            Cancel
          </button>
        )}
      </div>
    </form>
  )
}

// ---- Materials ------------------------------------------------------------------------------------------------

export function MaterialsSection({ job, canRecord, onUpdated }: SectionProps) {
  const [editing, setEditing] = useState<string | null>(null)
  const { busy, error, run } = useJobAction(onUpdated)

  return (
    <section className="card job-detail section" aria-labelledby="materials-heading">
      <h2 id="materials-heading">Materials</h2>
      {job.materials.length === 0 && <p className="status-text">No materials recorded yet.</p>}
      <ul className="record-list">
        {job.materials.map((material) =>
          editing === material.id ? (
            <li key={material.id}>
              <MaterialForm
                initial={material}
                submitLabel="Save"
                onSubmit={(input) => run(() => changeMaterial(job.appointmentId, material.id, input)).then((ok) => ok && setEditing(null))}
                onCancel={() => setEditing(null)}
                busy={busy}
              />
            </li>
          ) : (
            <li key={material.id}>
              <span className="cell-main">
                {material.quantity} {material.unit} · {material.description}
              </span>
              <span className="cell-detail">{material.recordedByName}</span>
              {canRecord && material.isOwn && (
                <span className="record-actions">
                  <button type="button" className="link-button" onClick={() => setEditing(material.id)} disabled={busy}>
                    Edit
                  </button>
                  <button
                    type="button"
                    className="link-button"
                    disabled={busy}
                    onClick={() => window.confirm('Delete this material?') && run(() => deleteMaterial(job.appointmentId, material.id))}
                  >
                    Delete
                  </button>
                </span>
              )}
            </li>
          ),
        )}
      </ul>
      <ErrorMessage message={error?.message ?? null} />
      {canRecord && editing === null && (
        <MaterialForm submitLabel="Add material" onSubmit={(input) => run(() => addMaterial(job.appointmentId, input))} busy={busy} />
      )}
    </section>
  )
}

interface MaterialFormProps {
  initial?: MaterialRecordResponse
  submitLabel: string
  onSubmit: (input: { description: string; quantity: number; unit: string }) => Promise<unknown>
  onCancel?: () => void
  busy: boolean
}

function MaterialForm({ initial, submitLabel, onSubmit, onCancel, busy }: MaterialFormProps) {
  const prefix = initial ? `material-${initial.id}` : 'material-new'
  const [description, setDescription] = useState(initial?.description ?? '')
  const [quantity, setQuantity] = useState(initial ? String(initial.quantity) : '1')
  const [unit, setUnit] = useState(initial?.unit ?? 'each')

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await onSubmit({ description: description.trim(), quantity: Number(quantity), unit: unit.trim() })
    if (!initial) {
      setDescription('')
      setQuantity('1')
    }
  }

  return (
    <form onSubmit={handleSubmit} className="record-form" aria-label={submitLabel}>
      <FormField id={`${prefix}-description`} label="Material">
        <input id={`${prefix}-description`} value={description} maxLength={200} onChange={(e) => setDescription(e.target.value)} required />
      </FormField>
      <div className="field-row">
        <FormField id={`${prefix}-quantity`} label="Quantity">
          <input
            id={`${prefix}-quantity`}
            type="number"
            inputMode="decimal"
            min="0.01"
            step="0.01"
            value={quantity}
            onChange={(e) => setQuantity(e.target.value)}
            required
          />
        </FormField>
        <FormField id={`${prefix}-unit`} label="Unit">
          <input id={`${prefix}-unit`} list="material-units" value={unit} maxLength={20} onChange={(e) => setUnit(e.target.value)} required />
        </FormField>
      </div>
      <datalist id="material-units">
        <option value="each" />
        <option value="m" />
        <option value="L" />
        <option value="kg" />
        <option value="box" />
      </datalist>
      <div className="actions">
        <button type="submit" className="button" disabled={busy || !description.trim() || !(Number(quantity) > 0) || !unit.trim()}>
          {busy ? 'Saving…' : submitLabel}
        </button>
        {onCancel && (
          <button type="button" className="button button-secondary" onClick={onCancel} disabled={busy}>
            Cancel
          </button>
        )}
      </div>
    </form>
  )
}

// ---- Notes (append-only) --------------------------------------------------------------------------------------

export function NotesSection({ job, canRecord, onUpdated }: SectionProps) {
  const [text, setText] = useState('')
  const { busy, error, run } = useJobAction(onUpdated)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (await run(() => addNote(job.appointmentId, text.trim()))) setText('')
  }

  return (
    <section className="card job-detail section" aria-labelledby="notes-heading">
      <h2 id="notes-heading">Notes</h2>
      {job.notes.length === 0 && <p className="status-text">No notes yet.</p>}
      <ul className="record-list">
        {job.notes.map((note) => (
          <li key={note.id}>
            <span className="preserve-lines">{note.text}</span>
            <span className="cell-detail">
              {note.recordedByName}, {formatNzDateTime(note.createdAtUtc)}
            </span>
          </li>
        ))}
      </ul>
      <ErrorMessage message={error?.message ?? null} />
      {canRecord && (
        <form onSubmit={handleSubmit} className="record-form" aria-label="Add note">
          <FormField id="note-text" label="Add a note" hint="Notes can't be changed later; add a new note to correct one.">
            <textarea id="note-text" rows={3} value={text} maxLength={2000} onChange={(e) => setText(e.target.value)} aria-describedby="note-text-hint" />
          </FormField>
          <div className="actions">
            <button type="submit" className="button" disabled={busy || !text.trim()}>
              {busy ? 'Saving…' : 'Add note'}
            </button>
          </div>
        </form>
      )}
    </section>
  )
}

// ---- Photos ---------------------------------------------------------------------------------------------------

export function PhotosSection({ job, canRecord, onUpdated }: SectionProps) {
  const [files, setFiles] = useState<File[]>([])
  const [caption, setCaption] = useState('')
  const [inputKey, setInputKey] = useState(0)
  const [editing, setEditing] = useState<{ id: string; caption: string } | null>(null)
  const { busy, error, run } = useJobAction(onUpdated)
  const remaining = MAX_PHOTOS_PER_JOB - job.photos.length

  async function upload(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (await run(() => uploadPhotos(job.appointmentId, files, caption))) {
      setFiles([])
      setCaption('')
      setInputKey((key) => key + 1) // clears the file input
    }
  }

  return (
    <section className="card job-detail section" aria-labelledby="photos-heading">
      <h2 id="photos-heading">Photos</h2>
      {job.photos.length === 0 && <p className="status-text">No photos yet.</p>}
      <ul className="photo-grid">
        {job.photos.map((photo) => {
          const url = myJobPhotoUrl(job.appointmentId, photo.id)
          return (
            <li key={photo.id}>
              <a href={url} target="_blank" rel="noreferrer">
                {isDisplayablePhoto(photo.contentType) ? (
                  <img src={url} alt={photo.caption ?? photo.originalFileName} loading="lazy" className="photo-large" />
                ) : (
                  <span className="photo-large file-icon">
                    <span className="file-icon-label">HEIC</span>
                    <span>Open</span>
                  </span>
                )}
              </a>
              {editing?.id === photo.id ? (
                <form
                  onSubmit={(event) => {
                    event.preventDefault()
                    void run(() => changePhotoCaption(job.appointmentId, photo.id, editing.caption)).then((ok) => ok && setEditing(null))
                  }}
                >
                  <input
                    aria-label="Caption"
                    value={editing.caption}
                    maxLength={200}
                    onChange={(e) => setEditing({ id: photo.id, caption: e.target.value })}
                  />
                  <span className="record-actions">
                    <button type="submit" className="link-button" disabled={busy}>
                      Save
                    </button>
                    <button type="button" className="link-button" onClick={() => setEditing(null)} disabled={busy}>
                      Cancel
                    </button>
                  </span>
                </form>
              ) : (
                <>
                  {photo.caption && <span className="cell-main">{photo.caption}</span>}
                  <span className="cell-detail">{photo.recordedByName}</span>
                  {canRecord && photo.isOwn && (
                    <span className="record-actions">
                      <button type="button" className="link-button" onClick={() => setEditing({ id: photo.id, caption: photo.caption ?? '' })} disabled={busy}>
                        Caption
                      </button>
                      <button
                        type="button"
                        className="link-button"
                        disabled={busy}
                        onClick={() => window.confirm('Delete this photo?') && run(() => deletePhoto(job.appointmentId, photo.id))}
                      >
                        Delete
                      </button>
                    </span>
                  )}
                </>
              )}
            </li>
          )
        })}
      </ul>
      <ErrorMessage message={error?.message ?? null} />
      {canRecord && remaining > 0 && (
        <form onSubmit={upload} className="record-form" aria-label="Add photos">
          <FormField
            id="photo-files"
            label="Take or choose photos"
            hint={`JPEG, PNG or HEIC, up to 10 MB each; up to ${Math.min(MAX_PHOTOS_PER_UPLOAD, remaining)} now (${remaining} of ${MAX_PHOTOS_PER_JOB} left).`}
          >
            <input
              key={inputKey}
              id="photo-files"
              type="file"
              accept="image/jpeg,image/png,image/heic"
              multiple
              onChange={(e) => setFiles(Array.from(e.target.files ?? []))}
              aria-describedby="photo-files-hint"
            />
          </FormField>
          <FormField id="photo-caption" label="Caption (optional)" hint='For example "Before" or "After".'>
            <input id="photo-caption" value={caption} maxLength={200} onChange={(e) => setCaption(e.target.value)} aria-describedby="photo-caption-hint" />
          </FormField>
          <div className="actions">
            <button
              type="submit"
              className="button"
              disabled={busy || files.length === 0 || files.length > Math.min(MAX_PHOTOS_PER_UPLOAD, remaining)}
            >
              {busy ? 'Uploading…' : files.length > 1 ? `Upload ${files.length} photos` : 'Upload photo'}
            </button>
          </div>
        </form>
      )}
    </section>
  )
}
