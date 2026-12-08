import { listWorkOrders } from '../../api/workOrders.ts'
import type { WorkOrderStatus } from '../../api/types.ts'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { formatDuration, formatNzDate, formatNzTimeRange } from '../../utils/newZealandTime.ts'
import { workOrderStatusFilters } from './workOrderActions.ts'

/** Work orders, newest first, filtered by status. */
export function WorkOrderListPage({ status }: { status: WorkOrderStatus | null }) {
  const { state, reload } = useApiData((signal) => listWorkOrders(status, signal), status ?? 'all')

  return (
    <main className="wide">
      <header className="page-header">
        <h1>Work orders</h1>
        <p className="page-subtitle">Draft and on-hold work orders need a visit booked; the technician column shows the scheduled or latest visit.</p>
      </header>

      <nav className="filter-tabs" aria-label="Filter by status">
        {workOrderStatusFilters.map((filter) => (
          <Link key={filter.label} route={{ page: 'workOrders', status: filter.status }} current={filter.status === status}>
            {filter.label}
          </Link>
        ))}
      </nav>

      <LoadingView state={state} onRetry={reload} loadingText="Loading work orders…">
        {(workOrders) =>
          workOrders.length === 0 ? (
            <p className="status-text">
              No work orders{status ? ` with status ${status}` : ''}. Convert a reviewed request to create one.
            </p>
          ) : (
            <div className="table-scroll">
              <table className="data-table">
                <thead>
                  <tr>
                    <th scope="col">Reference</th>
                    <th scope="col">Created</th>
                    <th scope="col">Job</th>
                    <th scope="col">Customer and address</th>
                    <th scope="col">Technician</th>
                    <th scope="col">Appointment</th>
                    <th scope="col">Priority</th>
                    <th scope="col">Status</th>
                  </tr>
                </thead>
                <tbody>
                  {workOrders.map((workOrder) => (
                    <tr key={workOrder.id}>
                      <td className="cell-nowrap">
                        <Link route={{ page: 'workOrder', id: workOrder.id }}>{workOrder.referenceNumber}</Link>
                      </td>
                      <td className="cell-nowrap">{formatNzDate(workOrder.createdAtUtc)}</td>
                      <td>
                        <span className="cell-main">{workOrder.title}</span>
                        <span className="cell-detail">
                          {workOrder.tradeTypeName} · {workOrder.serviceCategoryName} · {formatDuration(workOrder.estimatedDurationMinutes)}
                        </span>
                      </td>
                      <td>
                        <span className="cell-main">{workOrder.customerName}</span>
                        <span className="cell-detail">{workOrder.propertyAddress}</span>
                      </td>
                      <td>{workOrder.technicianName ?? '—'}</td>
                      <td className="cell-nowrap">
                        {workOrder.appointmentStartUtc && workOrder.appointmentEndUtc ? (
                          <>
                            <span className="cell-main">{formatNzDate(workOrder.appointmentStartUtc)}</span>
                            <span className="cell-detail">{formatNzTimeRange(workOrder.appointmentStartUtc, workOrder.appointmentEndUtc)}</span>
                          </>
                        ) : (
                          '—'
                        )}
                      </td>
                      <td>
                        <StatusBadge value={workOrder.priority} />
                      </td>
                      <td>
                        <StatusBadge value={workOrder.status} />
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
