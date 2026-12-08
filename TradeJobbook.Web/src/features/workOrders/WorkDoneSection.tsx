import { workOrderPhotoUrl } from '../../api/workOrders.ts'
import type { WorkOrderResponse } from '../../api/types.ts'
import { isDisplayablePhoto } from '../../components/photoFiles.ts'
import { formatDuration, formatNzDateTime, formatNzTimeRange, formatNzDate } from '../../utils/newZealandTime.ts'

/** What the technicians recorded on the job, across every visit (read-only for the office). */
export function WorkDoneSection({ workOrder }: { workOrder: WorkOrderResponse }) {
  const work = workOrder.workDone
  const nothingYet = !work.startedAtUtc && work.labour.length === 0 && work.notes.length === 0 && work.photos.length === 0

  return (
    <section className="card section" aria-labelledby="wo-work-heading">
      <h2 id="wo-work-heading">Work done</h2>

      {nothingYet ? (
        <p className="status-text">Nothing recorded yet. The technician records work on the job from My jobs.</p>
      ) : (
        <>
          <dl className="review-list">
            {work.startedAtUtc && (
              <>
                <dt>Started</dt>
                <dd>
                  {formatNzDateTime(work.startedAtUtc)} by {work.startedByName}
                </dd>
              </>
            )}
            {work.completedAtUtc && (
              <>
                <dt>Completed</dt>
                <dd>
                  {formatNzDateTime(work.completedAtUtc)} by {work.completedByName}
                </dd>
              </>
            )}
            {work.completionSummary && (
              <>
                <dt>Summary</dt>
                <dd className="preserve-lines">{work.completionSummary}</dd>
              </>
            )}
          </dl>

          <h3>Labour · {formatDuration(work.totalLabourMinutes)} in total</h3>
          {work.labour.length === 0 ? (
            <p className="status-text">No labour recorded.</p>
          ) : (
            <ul className="history-list">
              {work.labour.map((entry) => (
                <li key={entry.id}>
                  {formatNzDate(entry.startUtc)}, {formatNzTimeRange(entry.startUtc, entry.endUtc)} · {entry.recordedByName}
                  {entry.note && <span className="cell-detail preserve-lines">{entry.note}</span>}
                </li>
              ))}
            </ul>
          )}

          <h3>Materials</h3>
          {work.materials.length === 0 ? (
            <p className="status-text">No materials recorded.</p>
          ) : (
            <ul className="history-list">
              {work.materials.map((material) => (
                <li key={material.id}>
                  {material.quantity} {material.unit} · {material.description}
                  <span className="cell-detail">{material.recordedByName}</span>
                </li>
              ))}
            </ul>
          )}

          <h3>Notes</h3>
          {work.notes.length === 0 ? (
            <p className="status-text">No notes.</p>
          ) : (
            <ul className="history-list">
              {work.notes.map((note) => (
                <li key={note.id}>
                  <span className="preserve-lines">{note.text}</span>
                  <span className="cell-detail">
                    {note.recordedByName}, {formatNzDateTime(note.createdAtUtc)}
                  </span>
                </li>
              ))}
            </ul>
          )}

          <h3>Photos</h3>
          {work.photos.length === 0 ? (
            <p className="status-text">No photos.</p>
          ) : (
            <ul className="photo-grid">
              {work.photos.map((photo) => {
                const url = workOrderPhotoUrl(workOrder.id, photo.id)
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
                    {photo.caption && <span className="cell-main">{photo.caption}</span>}
                    <span className="cell-detail">{photo.recordedByName}</span>
                  </li>
                )
              })}
            </ul>
          )}
        </>
      )}
    </section>
  )
}
