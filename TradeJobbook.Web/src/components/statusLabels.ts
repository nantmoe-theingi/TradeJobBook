/** Readable names for status, outcome and priority values sent by the API ("InProgress" → "In progress"). */
const labels: Record<string, string> = {
  InProgress: 'In progress',
  OnHold: 'On hold',
  JobCompleted: 'Job completed',
  NeedsAnotherVisit: 'Needs another visit',
}

export function statusLabel(value: string): string {
  return labels[value] ?? value
}
