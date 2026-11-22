import { useEffect, useRef, useState } from 'react'

interface TemporaryPasswordDialogProps {
  technicianName: string
  email: string
  password: string
  /** Called when the dialog closes; the caller must then forget the password. */
  onClose: () => void
}

/**
 * Shows a newly issued temporary password once. It exists only in this dialog's memory while it is open: it is never
 * written to the address bar, browser storage or logs, and closing the dialog discards it.
 */
export function TemporaryPasswordDialog({ technicianName, email, password, onClose }: TemporaryPasswordDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [copyStatus, setCopyStatus] = useState<'idle' | 'copied' | 'failed'>('idle')

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) {
      dialog.showModal()
    }
  }, [])

  async function copy() {
    try {
      await navigator.clipboard.writeText(password)
      setCopyStatus('copied')
    } catch {
      setCopyStatus('failed')
    }
  }

  return (
    // Escape also closes a modal dialog; onClose runs either way.
    <dialog ref={dialogRef} className="dialog" aria-labelledby="temporary-password-heading" onClose={onClose}>
      <h2 id="temporary-password-heading">Temporary password for {technicianName}</h2>
      <p>
        Give this password to {technicianName} directly. They sign in with <strong>{email}</strong> and must choose their
        own password straight away.
      </p>
      <p className="temporary-password" aria-label="Temporary password">
        {password}
      </p>
      <p className="notice">This is the only time it is shown. If it is lost, issue a new temporary password.</p>
      <div className="actions">
        <button type="button" className="button button-secondary" onClick={copy}>
          Copy password
        </button>
        <span className="status-text" aria-live="polite">
          {copyStatus === 'copied' && 'Copied.'}
          {copyStatus === 'failed' && 'Could not copy; select the password and copy it instead.'}
        </span>
      </div>
      <div className="actions">
        <button type="button" className="button" onClick={() => dialogRef.current?.close()}>
          Done
        </button>
      </div>
    </dialog>
  )
}
