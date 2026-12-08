import { useState } from 'react'
import type { MyJobDetailsResponse } from '../../api/types.ts'
import { isConflictError, toErrorMessage } from '../../components/toErrorMessage.ts'

/**
 * Runs one action on a job (each returns the job as it now stands), tracking "busy" and the error to show. A 409 means
 * the job changed elsewhere (for example the visit was rescheduled), so the page offers to reload.
 */
export function useJobAction(onUpdated: (job: MyJobDetailsResponse) => void) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<{ message: string; conflict: boolean } | null>(null)

  async function run(action: () => Promise<MyJobDetailsResponse>): Promise<boolean> {
    setBusy(true)
    setError(null)
    try {
      onUpdated(await action())
      return true
    } catch (caught) {
      setError({ message: toErrorMessage(caught), conflict: isConflictError(caught) })
      return false
    } finally {
      setBusy(false)
    }
  }

  return { busy, error, run, clearError: () => setError(null) }
}
