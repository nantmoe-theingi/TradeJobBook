import { ApiError } from '../api/client.ts'

/** Turns any thrown value into a message suitable for the administrator. */
export function toErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message
  }
  return 'Something went wrong. Please try again.'
}
