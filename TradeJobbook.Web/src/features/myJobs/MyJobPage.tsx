import { getMyJob } from '../../api/myJobs.ts'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { formatNzDate, formatNzTimeRange } from '../../utils/newZealandTime.ts'
import { telHref } from './jobDays.ts'

/** One of the technician's jobs: when, where, who to call, and what to do. Read-only. */
export function MyJobPage({ id }: { id: string }) {
  const { state, reload } = useApiData((signal) => getMyJob(id, signal), id)

  return (
    <main className="my-jobs">
      <p className="breadcrumb">
        <Link route={{ page: 'myJobs', from: null }}>← My jobs</Link>
      </p>
      <LoadingView state={state} onRetry={reload} loadingText="Loading job…">
        {(job) => (
          <>
            <header className="page-header">
              <h1>{job.title}</h1>
              <p className="page-subtitle">
                {job.workOrderReferenceNumber} · {job.tradeTypeName} · {job.serviceCategoryName} <StatusBadge value={job.priority} />
              </p>
            </header>

            <section className="card job-detail" aria-label="When">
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
          </>
        )}
      </LoadingView>
    </main>
  )
}
