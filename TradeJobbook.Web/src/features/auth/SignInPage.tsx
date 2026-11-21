import { useState } from 'react'
import type { FormEvent } from 'react'
import { login } from '../../api/auth.ts'
import type { CurrentUserResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'

interface SignInPageProps {
  /** Shown above the form, e.g. "Your session has ended. Please sign in again." */
  notice: string | null
  onSignedIn: (user: CurrentUserResponse) => void
}

/** Email and password sign-in. The server's message is shown for any failure (it never reveals which part was wrong). */
export function SignInPage({ notice, onSignedIn }: SignInPageProps) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSubmitting(true)
    setError(null)

    try {
      const user = await login(email.trim(), password)
      setPassword('')
      onSignedIn(user)
    } catch (caught) {
      setError(toErrorMessage(caught))
      setSubmitting(false)
    }
  }

  return (
    <main className="sign-in">
      <header className="page-header">
        <h1>TradeJobbook</h1>
        <p className="page-subtitle">Sign in to record service requests.</p>
      </header>

      {notice && (
        <p className="notice" role="status">
          {notice}
        </p>
      )}

      <form className="card" onSubmit={handleSubmit} noValidate aria-labelledby="sign-in-heading">
        <h2 id="sign-in-heading">Sign in</h2>

        <FormField id="sign-in-email" label="Email">
          <input
            id="sign-in-email"
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            autoComplete="username"
            autoFocus
            required
          />
        </FormField>

        <FormField id="sign-in-password" label="Password">
          <input
            id="sign-in-password"
            type="password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            autoComplete="current-password"
            required
          />
        </FormField>

        <ErrorMessage message={error} />

        <div className="actions">
          <button type="submit" className="button" disabled={submitting || email.trim() === '' || password === ''}>
            {submitting ? 'Signing in…' : 'Sign in'}
          </button>
        </div>
      </form>
    </main>
  )
}
