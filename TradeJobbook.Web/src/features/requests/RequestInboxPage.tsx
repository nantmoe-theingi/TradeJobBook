import { listServiceRequests } from '../../api/requestReview.ts'
import type { ServiceRequestStatus } from '../../api/types.ts'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { formatDateOnly } from '../../utils/newZealandDate.ts'
import { formatNzDate } from '../../utils/newZealandTime.ts'
import { requestStatusFilters } from './requestStatus.ts'

interface RequestInboxPageProps {
  status: ServiceRequestStatus | null
}

/** The request inbox: the most recent service requests, newest first, filtered by status. */
export function RequestInboxPage({ status }: RequestInboxPageProps) {
  const { state, reload } = useApiData((signal) => listServiceRequests(status, signal), status ?? 'all')

  return (
    <main className="wide">
      <header className="page-header">
        <h1>Requests</h1>
        <p className="page-subtitle">Review new requests, then convert them into work orders.</p>
      </header>

      <nav className="filter-tabs" aria-label="Filter by status">
        {requestStatusFilters.map((filter) => (
          <Link key={filter.label} route={{ page: 'requests', status: filter.status }} current={filter.status === status}>
            {filter.label}
          </Link>
        ))}
      </nav>

      <LoadingView state={state} onRetry={reload} loadingText="Loading requests…">
        {(requests) =>
          requests.length === 0 ? (
            <p className="status-text">No requests{status ? ` with status ${status}` : ''}.</p>
          ) : (
            <div className="table-scroll">
              <table className="data-table">
                <thead>
                  <tr>
                    <th scope="col">Reference</th>
                    <th scope="col">Received</th>
                    <th scope="col">Job</th>
                    <th scope="col">Customer and address</th>
                    <th scope="col">Priority</th>
                    <th scope="col">Status</th>
                  </tr>
                </thead>
                <tbody>
                  {requests.map((request) => (
                    <tr key={request.id}>
                      <td>
                        <Link route={{ page: 'request', id: request.id }}>{request.referenceNumber}</Link>
                      </td>
                      <td>{formatNzDate(request.createdAtUtc)}</td>
                      <td>
                        <span className="cell-main">{request.title}</span>
                        <span className="cell-detail">
                          {request.tradeTypeName} · {request.serviceCategoryName}
                          {request.attachmentCount > 0 && ` · ${request.attachmentCount} photo${request.attachmentCount === 1 ? '' : 's'}`}
                          {request.preferredServiceDate && ` · Preferred ${formatDateOnly(request.preferredServiceDate)}`}
                        </span>
                      </td>
                      <td>
                        <span className="cell-main">{request.customerName}</span>
                        <span className="cell-detail">{request.propertyAddress}</span>
                      </td>
                      <td>
                        <StatusBadge value={request.priority} />
                      </td>
                      <td>
                        <StatusBadge value={request.status} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }
      </LoadingView>
    </main>
  )
}
