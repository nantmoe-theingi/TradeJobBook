import { useState } from 'react'
import type { FormEvent } from 'react'
import { changePassword } from '../../api/auth.ts'
import type { CurrentUserResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { Link } from '../../routing/Link.tsx'
import { newPasswordProblems, PASSWORD_MIN_LENGTH } from './passwordRules.ts'

interface ChangePasswordPageProps {
  /** True after signing in with a temporary password: nothing else is available until it is changed. */
  required: boolean
  onChanged: (user: CurrentUserResponse) => void
}

/** Change your own password. Passwords stay in this form only and are cleared as soon as the change is made. */
export function ChangePasswordPage({ required, onChanged }: ChangePasswordPageProps) {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState(false)

  const problems = newPasswordProblems(current, next, confirmation)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    try {
      const user = await changePassword({ currentPassword: current, newPassword: next })
      setCurrent('')
      setNext('')
      setConfirmation('')
      setDone(true)
      onChanged(user)
    } catch (caught) {
      setError(toErrorMessage(caught))
    } finally {
      setSaving(false)
    }
  }

  return (
    <main className="sign-in">
      <header className="page-header">
        <h1>{required ? 'Choose your password' : 'Change password'}</h1>
        <p className="page-subtitle">
          {required
            ? 'You signed in with a temporary password. Choose your own password to continue.'
            : 'Your other signed-in devices will be signed out within five minutes.'}
        </p>
      </header>

      {done && !required && (
        <p className="notice" role="status">
          Your password has been changed.
        </p>
      )}

      <form className="card" onSubmit={handleSubmit} noValidate aria-label="Change password">
        <FormField id="current-password" label={required ? 'Temporary password' : 'Current password'}>
          <input id="current-password" type="password" value={current} onChange={(e) => setCurrent(e.target.value)} autoComplete="current-password" required />
        </FormField>
        <FormField
          id="new-password"
          label="New password"
          hint={`At least ${PASSWORD_MIN_LENGTH} characters, with an uppercase letter, a lowercase letter and a number.`}
        >
          <input
            id="new-password"
            type="password"
            value={next}
            onChange={(e) => setNext(e.target.value)}
            autoComplete="new-password"
            aria-describedby="new-password-hint"
            required
          />
        </FormField>
        <FormField id="confirm-password" label="Confirm new password">
          <input id="confirm-password" type="password" value={confirmation} onChange={(e) => setConfirmation(e.target.value)} autoComplete="new-password" required />
        </FormField>

        {next !== '' && problems.length > 0 && (
          <ul className="error-list field-hint" aria-live="polite">
            {problems.map((problem) => (
              <li key={problem}>{problem}</li>
            ))}
          </ul>
        )}
        <ErrorMessage message={error} />

        <div className="actions">
          <button type="submit" className="button" disabled={saving || current === '' || problems.length > 0}>
            {saving ? 'Saving…' : 'Change password'}
          </button>
          {!required && <Link route={{ page: 'home' }}>Cancel</Link>}
        </div>
      </form>
    </main>
  )
}
