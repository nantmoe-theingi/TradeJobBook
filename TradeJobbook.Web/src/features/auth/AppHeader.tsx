import { useState } from 'react'
import { logout } from '../../api/auth.ts'
import type { CurrentUserResponse } from '../../api/types.ts'
import { Link } from '../../routing/Link.tsx'
import type { Route } from '../../routing/routes.ts'
import { navigationFor, roleLabel } from './roles.ts'

interface AppHeaderProps {
  user: CurrentUserResponse
  /** The page being shown, to highlight its section in the menu. */
  currentPage: Route['page']
  onSignedOut: () => void
}

/** Who is signed in, the menu for their role, Change password, and Sign out. */
export function AppHeader({ user, currentPage, onSignedOut }: AppHeaderProps) {
  const [signingOut, setSigningOut] = useState(false)
  // While a temporary password must be changed, nothing else is available, so no menu is shown.
  const navigation = user.passwordChangeRequired ? [] : navigationFor(user)

  async function handleSignOut() {
    setSigningOut(true)
    try {
      await logout()
    } catch {
      // Even if the server couldn't be told (e.g. the session had already ended), sign out on this screen.
    }
    onSignedOut()
  }

  return (
    <header className="app-header">
      <span className="app-name">TradeJobbook</span>
      {navigation.length > 0 && (
        <nav className="app-nav" aria-label="Main">
          {navigation.map((item) => (
            <Link key={item.label} route={item.route} current={item.section.includes(currentPage)}>
              {item.label}
            </Link>
          ))}
        </nav>
      )}
      <span className="app-user">
        Signed in as <strong>{user.displayName}</strong> ({roleLabel(user)})
      </span>
      {!user.passwordChangeRequired && (
        <Link route={{ page: 'changePassword' }} className="app-header-link" current={currentPage === 'changePassword'}>
          Change password
        </Link>
      )}
      <button type="button" className="button button-secondary" onClick={handleSignOut} disabled={signingOut}>
        {signingOut ? 'Signing out…' : 'Sign out'}
      </button>
    </header>
  )
}
