import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { toErrorMessage } from './toErrorMessage.ts'

export type LoadState<T> = { status: 'loading' } | { status: 'done'; data: T } | { status: 'error'; message: string }

/**
 * Loads data for a page, cancelling the request if the page changes or closes first.
 *
 * @param load fetches the data; it may be a new function on every render.
 * @param key loads again whenever this changes (for example the record ID or the chosen filter).
 * @returns `setData` replaces the data with a newer copy, e.g. the updated record an action returned.
 */
export function useApiData<T>(load: (signal: AbortSignal) => Promise<T>, key: string) {
  const [reloadCount, setReloadCount] = useState(0)
  const loadRef = useRef(load)

  // Each result remembers which request it answers; until the current request has answered, the state is loading.
  const requestKey = `${key}#${reloadCount}`
  const [result, setResult] = useState<{ requestKey: string; state: LoadState<T> } | null>(null)
  const state: LoadState<T> = result?.requestKey === requestKey ? result.state : { status: 'loading' }

  // Always call the latest `load`, without restarting the request every time the page re-renders.
  useLayoutEffect(() => {
    loadRef.current = load
  })

  useEffect(() => {
    const controller = new AbortController()

    loadRef.current(controller.signal).then(
      (data) => setResult({ requestKey, state: { status: 'done', data } }),
      (error: unknown) => {
        if (!controller.signal.aborted) {
          setResult({ requestKey, state: { status: 'error', message: toErrorMessage(error) } })
        }
      },
    )

    return () => controller.abort()
  }, [requestKey])

  return {
    state,
    reload: () => setReloadCount((count) => count + 1),
    setData: (data: T) => setResult({ requestKey, state: { status: 'done', data } }),
  }
}
