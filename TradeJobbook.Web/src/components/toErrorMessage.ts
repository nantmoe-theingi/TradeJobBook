import { ApiError } from '../api/client.ts'

/** Turns any thrown value into a message suitable for the administrator. */
export function toErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message
  }
  return 'Something went wrong. Please try again.'
}

/** True for 409 Conflict: the data changed (someone else acted first, or a rule about the current state applies). */
export function isConflictError(error: unknown): boolean {
  return error instanceof ApiError && error.status === 409
}
