import { getWeekSchedule } from '../../api/schedule.ts'
import { listTradeTypes } from '../../api/tradeTypes.ts'
import type { Id } from '../../api/types.ts'
import { LoadingView } from '../../components/LoadingView.tsx'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { navigate } from '../../routing/useRoute.ts'
import { newZealandToday } from '../../utils/newZealandDate.ts'
import { addDays, formatDateOnlyShort, formatNzTimeRange, mondayOf } from '../../utils/newZealandTime.ts'
import { buildWeekRows, calendarAppointmentState } from './weekGrid.ts'

interface WeekSchedulePageProps {
  /** Any date in the week to show ("yyyy-MM-dd"); this week when null. */
  week: string | null
  tradeTypeId: Id | null
}

/** The weekly calendar: technicians as rows, Monday to Sunday (New Zealand time) as columns. */
export function WeekSchedulePage({ week, tradeTypeId }: WeekSchedulePageProps) {
  const thisMonday = mondayOf(newZealandToday())
  const monday = week ? mondayOf(week) : thisMonday
  const { state, reload } = useApiData((signal) => getWeekSchedule(monday, tradeTypeId, signal), `${monday}|${tradeTypeId ?? ''}`)
  const tradeTypes = useApiData((signal) => listTradeTypes(signal), 'trade-types')

  const goToWeek = (date: string, trade: Id | null = tradeTypeId) =>
    navigate({ page: 'schedule', week: date === thisMonday ? null : date, tradeTypeId: trade })

  return (
    <main className="wide">
      <header className="page-header">
        <h1>Schedule</h1>
        <p className="page-subtitle">
          Week of {formatDateOnlyShort(monday)} – {formatDateOnlyShort(addDays(monday, 6))}, New Zealand time.
        </p>
      </header>

      <div className="toolbar">
        <div className="actions">
          <button type="button" className="button button-secondary" onClick={() => goToWeek(addDays(monday, -7))}>
            ← Previous week
          </button>
          <button type="button" className="button button-secondary" onClick={() => goToWeek(thisMonday)} disabled={monday === thisMonday}>
            This week
          </button>
          <button type="button" className="button button-secondary" onClick={() => goToWeek(addDays(monday, 7))}>
            Next week →
          </button>
        </div>
        <label className="inline-field">
          Trade{' '}
          <select value={tradeTypeId ?? ''} onChange={(event) => goToWeek(monday, event.target.value || null)}>
            <option value="">All trades</option>
            {tradeTypes.state.status === 'done' &&
              tradeTypes.state.data.map((trade) => (
                <option key={trade.id} value={trade.id}>
                  {trade.name}
                </option>
              ))}
          </select>
        </label>
      </div>

      <LoadingView state={state} onRetry={reload} loadingText="Loading schedule…">
        {(schedule) => {
          const rows = buildWeekRows(schedule)
          if (rows.length === 0) {
            return <p className="status-text">No technicians to show. Add technicians and their skills under Technicians.</p>
          }
          const today = newZealandToday()
          return (
            // Scrolls sideways inside its own box on narrow screens, so the page itself never scrolls sideways.
            <div className="calendar-scroll" tabIndex={0} aria-label="Weekly schedule">
              <table className="calendar">
                <thead>
                  <tr>
                    <th scope="col">Technician</th>
                    {schedule.days.map((date) => (
                      <th scope="col" key={date} className={date === today ? 'calendar-today' : undefined}>
                        {formatDateOnlyShort(date)}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {rows.map((row) => (
                    <tr key={row.technician.technicianId}>
                      <th scope="row">
                        <Link route={{ page: 'technician', id: row.technician.technicianId }}>{row.technician.displayName}</Link>
                        {!row.technician.isActive && <span className="cell-detail">Inactive</span>}
                      </th>
                      {row.cells.map((cell) => (
                        <td key={cell.date} className={cell.workingHours ? undefined : 'calendar-off'}>
                          <span className="calendar-hours">{cell.workingHours ?? 'Day off'}</span>
                          {cell.timeOff.map((label) => (
                            <span key={label} className="calendar-time-off">
                              Time off: {label}
                            </span>
                          ))}
                          {cell.appointments.map((appointment) => {
                            const state = calendarAppointmentState(appointment)
                            return (
                            <Link
                              key={appointment.appointmentId}
                              route={{ page: 'workOrder', id: appointment.workOrderId }}
                              className={`calendar-appointment priority-${appointment.priority.toLowerCase()} calendar-${state.kind}`}
                            >
                              <span className="calendar-appointment-time">{formatNzTimeRange(appointment.startUtc, appointment.endUtc)}</span>
                              {state.label && <span className="calendar-state">{state.label}</span>}
                              <span>
                                {appointment.workOrderReferenceNumber} · {appointment.title}
                              </span>
                              <span className="cell-detail">{appointment.customerName}</span>
                            </Link>
                            )
                          })}
                        </td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }}
      </LoadingView>
    </main>
  )
}
