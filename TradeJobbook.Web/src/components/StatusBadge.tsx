interface StatusBadgeProps {
  /** A status or priority name, e.g. "New", "Scheduled", "Urgent". */
  value: string
}

/** A small coloured label for statuses and priorities. The text itself carries the meaning, not just the colour. */
export function StatusBadge({ value }: StatusBadgeProps) {
  return <span className={`badge badge-${value.toLowerCase()}`}>{value}</span>
}
