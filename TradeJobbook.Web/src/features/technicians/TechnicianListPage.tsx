import { useState } from 'react'
import type { FormEvent } from 'react'
import { createTechnician, listTechnicians } from '../../api/technicians.ts'
import type { Id } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { LoadingView } from '../../components/LoadingView.tsx'
import { StatusBadge } from '../../components/StatusBadge.tsx'
import { TemporaryPasswordDialog } from '../../components/TemporaryPasswordDialog.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { useApiData } from '../../components/useApiData.ts'
import { Link } from '../../routing/Link.tsx'
import { navigate } from '../../routing/useRoute.ts'

/** Technicians, active and inactive, and adding a new one. */
export function TechnicianListPage() {
  const { state, reload } = useApiData((signal) => listTechnicians(signal), 'technicians')
  const [adding, setAdding] = useState(false)

  return (
    <main className="wide">
      <header className="page-header">
        <h1>Technicians</h1>
        <p className="page-subtitle">Add technicians and manage their skills, working hours and time off.</p>
      </header>

      {adding ? (
        <AddTechnicianForm onClose={() => setAdding(false)} />
      ) : (
        <div className="actions section">
          <button type="button" className="button" onClick={() => setAdding(true)}>
            Add technician
          </button>
        </div>
      )}

      <LoadingView state={state} onRetry={reload} loadingText="Loading technicians…">
        {(technicians) =>
          technicians.length === 0 ? (
            <p className="status-text">No technicians yet.</p>
          ) : (
            <div className="table-scroll">
              <table className="data-table">
                <thead>
                  <tr>
                    <th scope="col">Name</th>
                    <th scope="col">Email</th>
                    <th scope="col">Phone</th>
                    <th scope="col">Skills</th>
                    <th scope="col">Status</th>
                  </tr>
                </thead>
                <tbody>
                  {technicians.map((technician) => (
                    <tr key={technician.id}>
                      <td>
                        <Link route={{ page: 'technician', id: technician.id }}>{technician.displayName}</Link>
                      </td>
                      <td>{technician.email}</td>
                      <td>{technician.phone ?? '—'}</td>
                      <td>{technician.serviceCategoryIds.length === 0 ? 'None yet' : technician.serviceCategoryIds.length}</td>
                      <td>
                        <StatusBadge value={technician.isActive ? 'Active' : 'Inactive'} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }
      </LoadingView>
    </main>
  )
}

/** Creates the Technician account and profile, then shows the temporary password once. */
function AddTechnicianForm({ onClose }: { onClose: () => void }) {
  const [displayName, setDisplayName] = useState('')
  const [email, setEmail] = useState('')
  const [phone, setPhone] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  // Held only while the dialog is open; cleared as soon as it closes.
  const [issued, setIssued] = useState<{ id: Id; name: string; email: string; password: string } | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    try {
      const created = await createTechnician({ displayName: displayName.trim(), email: email.trim(), phone: phone.trim() || null })
      setIssued({
        id: created.technician.id,
        name: created.technician.displayName,
        email: created.technician.email,
        password: created.temporaryPassword,
      })
    } catch (caught) {
      setError(toErrorMessage(caught))
      setSaving(false)
    }
  }

  function handleDialogClosed() {
    const technicianId = issued?.id
    setIssued(null)
    // Next step: give them skills on their profile.
    if (technicianId) navigate({ page: 'technician', id: technicianId })
  }

  return (
    <form className="card section" onSubmit={handleSubmit} aria-labelledby="add-technician-heading">
      <h2 id="add-technician-heading">Add technician</h2>
      <p className="step-context">
        This creates their sign-in account with a temporary password and Monday–Friday 8:00 am – 5:00 pm working hours. Add
        their skills next.
      </p>
      <div className="field-row">
        <FormField id="new-technician-name" label="Name">
          <input id="new-technician-name" value={displayName} maxLength={100} onChange={(e) => setDisplayName(e.target.value)} required autoComplete="off" />
        </FormField>
        <FormField id="new-technician-email" label="Email (used to sign in)">
          <input id="new-technician-email" type="email" value={email} maxLength={254} onChange={(e) => setEmail(e.target.value)} required autoComplete="off" />
        </FormField>
        <FormField id="new-technician-phone" label="Phone (optional)">
          <input id="new-technician-phone" type="tel" value={phone} maxLength={30} onChange={(e) => setPhone(e.target.value)} autoComplete="off" />
        </FormField>
      </div>
      <ErrorMessage message={error} />
      <div className="actions">
        <button type="submit" className="button" disabled={saving || displayName.trim() === '' || email.trim() === ''}>
          {saving ? 'Adding…' : 'Add technician'}
        </button>
        <button type="button" className="button button-secondary" onClick={onClose} disabled={saving}>
          Cancel
        </button>
      </div>

      {issued && (
        <TemporaryPasswordDialog technicianName={issued.name} email={issued.email} password={issued.password} onClose={handleDialogClosed} />
      )}
    </form>
  )
}
