import { listMyJobs } from '../../api/myJobs.ts'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { newZealandToday } from '../../utils/newZealandDate.ts'
import { addDays, formatDateOnlyShort, formatNzTimeRange } from '../../utils/newZealandTime.ts'
import { groupJobsByDay } from './jobDays.ts'

/** Two weeks at a time. */
const PERIOD_DAYS = 14

/** A technician's own visits, grouped by day, with where each job stands. Phone-friendly. */
export function MyJobsPage({ from }: { from: string | null }) {
  const today = newZealandToday()
  const first = from ?? today
  const last = addDays(first, PERIOD_DAYS - 1)
  const { state, reload } = useApiData((signal) => listMyJobs(first, last, signal), first)

  return (
    <main className="my-jobs">
      <header className="page-header">
        <h1>My jobs</h1>
        <p className="page-subtitle">
          {formatDateOnlyShort(first)} – {formatDateOnlyShort(last)}
        </p>
      </header>

      <nav className="period-nav" aria-label="Choose dates">
        <Link route={{ page: 'myJobs', from: addDays(first, -PERIOD_DAYS) }}>← Earlier</Link>
        {first !== today && <Link route={{ page: 'myJobs', from: null }}>From today</Link>}
        <Link route={{ page: 'myJobs', from: addDays(first, PERIOD_DAYS) }}>Later →</Link>
      </nav>

      <LoadingView state={state} onRetry={reload} loadingText="Loading your jobs…">
        {(result) => {
          const days = groupJobsByDay(result.jobs, today)
          if (days.length === 0) {
            return <p className="status-text">No jobs booked for these two weeks.</p>
          }
          return days.map((day) => (
            <section key={day.date} className="job-day" aria-labelledby={`day-${day.date}`}>
              <h2 id={`day-${day.date}`}>{day.label}</h2>
              <ul className="job-list">
                {day.jobs.map((job) => (
                  <li key={job.appointmentId}>
                    <Link route={{ page: 'myJob', id: job.appointmentId }} className="job-card">
                      <span className="job-time">{formatNzTimeRange(job.startUtc, job.endUtc)}</span>
                      <span className="cell-main">{job.title}</span>
                      <span>{job.customerName}</span>
                      <span className="cell-detail">{job.propertyAddress}</span>
                      <span className="badge-row">
                        {job.appointmentStatus === 'Completed' ? (
                          <StatusBadge value={job.outcome ?? 'Completed'} />
                        ) : job.workOrderStatus === 'InProgress' ? (
                          <StatusBadge value="InProgress" />
                        ) : null}
                        {(job.priority === 'Urgent' || job.priority === 'High') && <StatusBadge value={job.priority} />}
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            </section>
          ))
        }}
      </LoadingView>
    </main>
  )
}
