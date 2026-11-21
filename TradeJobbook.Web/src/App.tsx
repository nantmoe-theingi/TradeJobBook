import { useEffect, useState } from 'react'
import { getCurrentUser } from './api/auth.ts'
import { clearAntiforgeryToken, setUnauthorizedListener } from './api/client.ts'
import type { CurrentUserResponse } from './api/types.ts'
import { toErrorMessage } from './components/toErrorMessage.ts'
import { AppHeader } from './features/auth/AppHeader.tsx'
import { canCreateServiceRequests } from './features/auth/roles.ts'
import { SignInPage } from './features/auth/SignInPage.tsx'
import { NewServiceRequestPage } from './features/serviceRequest/NewServiceRequestPage.tsx'

const SESSION_ENDED = 'Your session has ended. Please sign in again. Anything you had entered has been kept.'

type Session =
  | { status: 'checking' }
  | { status: 'signedOut'; notice: string | null }
  | { status: 'signedIn'; user: CurrentUserResponse }

function App() {
  const [session, setSession] = useState<Session>({ status: 'checking' })

  // The user whose New service request page is open. It stays open (hidden) while signed out after a
  // session ends, so an unsaved request survives signing in again as the same person.
  const [pageOwner, setPageOwner] = useState<CurrentUserResponse | null>(null)

  useEffect(() => {
    const controller = new AbortController()

    getCurrentUser(controller.signal).then(
      (user) => {
        setSession(user ? { status: 'signedIn', user } : { status: 'signedOut', notice: null })
        setPageOwner(user)
      },
      (error: unknown) => {
        if (!controller.signal.aborted) {
          setSession({ status: 'signedOut', notice: toErrorMessage(error) })
        }
      },
    )

    return () => controller.abort()
  }, [])

  // Any request that gets 401 while signed in means the session ended (idle timeout, 8-hour limit, or revoked).
  useEffect(() => {
    setUnauthorizedListener(() => {
      clearAntiforgeryToken()
      setSession((current) => (current.status === 'signedIn' ? { status: 'signedOut', notice: SESSION_ENDED } : current))
    })
    return () => setUnauthorizedListener(null)
  }, [])

  function handleSignedIn(user: CurrentUserResponse) {
    setSession({ status: 'signedIn', user })
    // A different person signing in starts with a fresh page rather than someone else's unsaved request.
    setPageOwner((owner) => (owner?.id === user.id ? owner : user))
  }

  function handleSignedOut() {
    setSession({ status: 'signedOut', notice: null })
    setPageOwner(null)
  }

  if (session.status === 'checking') {
    return (
      <main>
        <p className="status-text" aria-live="polite">
          Loading…
        </p>
      </main>
    )
  }

  const signedInUser = session.status === 'signedIn' ? session.user : null

  return (
    <>
      {signedInUser && <AppHeader user={signedInUser} onSignedOut={handleSignedOut} />}

      {session.status === 'signedOut' && <SignInPage notice={session.notice} onSignedIn={handleSignedIn} />}

      {signedInUser && !canCreateServiceRequests(signedInUser) && (
        <main>
          <p className="notice" role="status">
            Your role doesn&apos;t have access to creating service requests.
          </p>
        </main>
      )}

      {pageOwner && canCreateServiceRequests(pageOwner) && (
        <div hidden={signedInUser?.id !== pageOwner.id}>
          <NewServiceRequestPage key={pageOwner.id} />
        </div>
      )}
    </>
  )
}

export default App
