import { useEffect, useState } from 'react'
import { getCurrentUser } from './api/auth.ts'
import { clearAntiforgeryToken, setUnauthorizedListener } from './api/client.ts'
import type { CurrentUserResponse } from './api/types.ts'
import { toErrorMessage } from './components/toErrorMessage.ts'
import { AppHeader } from './features/auth/AppHeader.tsx'
import { ChangePasswordPage } from './features/auth/ChangePasswordPage.tsx'
import { canCreateServiceRequests, resolveScreen } from './features/auth/roles.ts'
import type { Screen } from './features/auth/roles.ts'
import { SignInPage } from './features/auth/SignInPage.tsx'
import { MyJobPage } from './features/myJobs/MyJobPage.tsx'
import { MyJobsPage } from './features/myJobs/MyJobsPage.tsx'
import { RequestInboxPage } from './features/requests/RequestInboxPage.tsx'
import { RequestReviewPage } from './features/requests/RequestReviewPage.tsx'
import { WeekSchedulePage } from './features/schedule/WeekSchedulePage.tsx'
import { NewServiceRequestPage } from './features/serviceRequest/NewServiceRequestPage.tsx'
import { TechnicianListPage } from './features/technicians/TechnicianListPage.tsx'
import { TechnicianPage } from './features/technicians/TechnicianPage.tsx'
import { WorkOrderListPage } from './features/workOrders/WorkOrderListPage.tsx'
import { WorkOrderPage } from './features/workOrders/WorkOrderPage.tsx'
import { Link } from './routing/Link.tsx'
import { navigate, useRoute } from './routing/useRoute.ts'

const SESSION_ENDED = 'Your session has ended. Please sign in again. Anything you had entered has been kept.'

type Session =
  | { status: 'checking' }
  | { status: 'signedOut'; notice: string | null }
  | { status: 'signedIn'; user: CurrentUserResponse }

function App() {
  const [session, setSession] = useState<Session>({ status: 'checking' })
  const route = useRoute()

  // The user whose New service request page is open. It stays open (hidden) while signed out after a session ends,
  // and while other pages are shown, so an unsaved request survives signing in again or visiting another page.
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

  function handlePasswordChanged(user: CurrentUserResponse, wasRequired: boolean) {
    setSession({ status: 'signedIn', user })
    if (wasRequired) {
      // The temporary password is gone; carry on to the page the user was trying to reach (or their home page).
      if (route.page === 'changePassword') navigate({ page: 'home' })
    }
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
  const screen = signedInUser ? resolveScreen(signedInUser, route) : null
  const showingNewRequest = screen?.kind === 'office' && screen.route.page === 'newRequest'

  return (
    <>
      {signedInUser && (
        <AppHeader
          user={signedInUser}
          currentPage={screen?.kind === 'office' || screen?.kind === 'technician' ? screen.route.page : route.page}
          onSignedOut={handleSignedOut}
        />
      )}

      {session.status === 'signedOut' && <SignInPage notice={session.notice} onSignedIn={handleSignedIn} />}

      {screen && <ScreenView screen={screen} onPasswordChanged={handlePasswordChanged} />}

      {pageOwner && canCreateServiceRequests(pageOwner) && (
        <div hidden={signedInUser?.id !== pageOwner.id || !showingNewRequest}>
          <NewServiceRequestPage key={pageOwner.id} />
        </div>
      )}
    </>
  )
}

interface ScreenViewProps {
  screen: Screen
  onPasswordChanged: (user: CurrentUserResponse, wasRequired: boolean) => void
}

function ScreenView({ screen, onPasswordChanged }: ScreenViewProps) {
  switch (screen.kind) {
    case 'changePassword':
      return <ChangePasswordPage key={String(screen.required)} required={screen.required} onChanged={(user) => onPasswordChanged(user, screen.required)} />
    case 'noAccess':
      return (
        <main>
          <p className="notice" role="status">
            Your role doesn&apos;t have access to this page.
          </p>
        </main>
      )
    case 'notFound':
      return (
        <main>
          <h1>Page not found</h1>
          <p>
            <Link route={{ page: 'home' }}>Go to the home page</Link>
          </p>
        </main>
      )
    case 'office':
      return <OfficePage route={screen.route} />
    case 'technician':
      return screen.route.page === 'myJobs' ? (
        <MyJobsPage from={screen.route.from} />
      ) : (
        <MyJobPage key={screen.route.id} id={screen.route.id} />
      )
  }
}

function OfficePage({ route }: { route: Extract<Screen, { kind: 'office' }>['route'] }) {
  switch (route.page) {
    case 'newRequest':
      // Kept mounted by App so an unsaved request survives visiting other pages.
      return null
    case 'requests':
      return <RequestInboxPage status={route.status} />
    case 'request':
      return <RequestReviewPage key={route.id} id={route.id} />
    case 'workOrders':
      return <WorkOrderListPage status={route.status} />
    case 'workOrder':
      return <WorkOrderPage key={route.id} id={route.id} />
    case 'schedule':
      return <WeekSchedulePage week={route.week} tradeTypeId={route.tradeTypeId} />
    case 'technicians':
      return <TechnicianListPage />
    case 'technician':
      return <TechnicianPage key={route.id} id={route.id} />
  }
}

export default App
