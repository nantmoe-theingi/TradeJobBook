import { useEffect, useState } from 'react'
import { parseRoute, routeHref } from './routes.ts'
import type { Route } from './routes.ts'

/** The current page, updated whenever the address changes (links, back and forward, or navigate()). */
export function useRoute(): Route {
  const [route, setRoute] = useState<Route>(() => parseRoute(window.location.hash))

  useEffect(() => {
    const update = () => setRoute(parseRoute(window.location.hash))
    window.addEventListener('hashchange', update)
    return () => window.removeEventListener('hashchange', update)
  }, [])

  return route
}

/** Goes to a page (adds a history entry, so Back returns here). */
export function navigate(route: Route): void {
  window.location.hash = routeHref(route)
  window.scrollTo({ top: 0 })
}
