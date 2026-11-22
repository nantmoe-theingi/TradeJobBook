import type { ConflictingAppointment } from '../api/client.ts'
import { describeConflict } from '../features/technicians/conflicts.ts'
import { Link } from '../routing/Link.tsx'

interface ConflictListProps {
  conflicts: ConflictingAppointment[]
}

/** The booked appointments that stopped a profile change, each linking to its work order so it can be reassigned. */
export function ConflictList({ conflicts }: ConflictListProps) {
  if (conflicts.length === 0) {
    return null
  }

  return (
    <ul className="conflict-list">
      {conflicts.map((conflict) => (
        <li key={conflict.appointmentId}>
          <Link route={{ page: 'workOrder', id: conflict.workOrderId }}>{conflict.workOrderReferenceNumber}</Link>
          {' · '}
          {describeConflict(conflict)}
        </li>
      ))}
    </ul>
  )
}
