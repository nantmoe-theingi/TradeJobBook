import { useState } from 'react'
import { logout } from '../../api/auth.ts'
import type { CurrentUserResponse } from '../../api/types.ts'
import { roleLabel } from './roles.ts'

interface AppHeaderProps {
  user: CurrentUserResponse
  onSignedOut: () => void
}

/** Shows who is signed in, with a Sign out button. */
export function AppHeader({ user, onSignedOut }: AppHeaderProps) {
  const [signingOut, setSigningOut] = useState(false)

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
      <span className="app-user">
        Signed in as <strong>{user.displayName}</strong> ({roleLabel(user)})
      </span>
      <button type="button" className="button button-secondary" onClick={handleSignOut} disabled={signingOut}>
        {signingOut ? 'Signing out…' : 'Sign out'}
      </button>
    </header>
  )
}
