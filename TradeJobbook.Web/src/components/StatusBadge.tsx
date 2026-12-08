import { statusLabel } from './statusLabels.ts'

interface StatusBadgeProps {
  /** A status, outcome or priority value from the API, e.g. "New", "InProgress", "NeedsAnotherVisit", "Urgent". */
  value: string
}

/** A small coloured label for statuses and priorities. The text itself carries the meaning, not just the colour. */
export function StatusBadge({ value }: StatusBadgeProps) {
  return <span className={`badge badge-${value.toLowerCase()}`}>{statusLabel(value)}</span>
}
