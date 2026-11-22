import type { ReactNode } from 'react'
import { ErrorMessage } from './ErrorMessage.tsx'
import type { LoadState } from './useApiData.ts'

interface LoadingViewProps<T> {
  state: LoadState<T>
  onRetry: () => void
  loadingText?: string
  children: (data: T) => ReactNode
}

/** Shows "Loading…", the error with a Try again button, or the loaded content. */
export function LoadingView<T>({ state, onRetry, loadingText = 'Loading…', children }: LoadingViewProps<T>) {
  if (state.status === 'loading') {
    return (
      <p className="status-text" aria-live="polite">
        {loadingText}
      </p>
    )
  }

  if (state.status === 'error') {
    return (
      <>
        <ErrorMessage message={state.message} />
        <button type="button" className="button button-secondary" onClick={onRetry}>
          Try again
        </button>
      </>
    )
  }

  return <>{children(state.data)}</>
}
