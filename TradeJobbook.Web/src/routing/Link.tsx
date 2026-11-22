import type { ReactNode } from 'react'
import { routeHref } from './routes.ts'
import type { Route } from './routes.ts'

interface LinkProps {
  route: Route
  children: ReactNode
  className?: string
  current?: boolean
}

/** A normal link to another page of the app (works with middle-click, new tabs and the Back button). */
export function Link({ route, children, className, current }: LinkProps) {
  return (
    <a href={routeHref(route)} className={className} aria-current={current ? 'page' : undefined}>
      {children}
    </a>
  )
}
