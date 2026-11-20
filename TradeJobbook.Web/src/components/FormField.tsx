import type { ReactNode } from 'react'

interface FormFieldProps {
  /** Must match the id of the input inside, so the label is linked to it. */
  id: string
  label: string
  hint?: string
  children: ReactNode
}

/** A label, optional hint, and input stacked together. */
export function FormField({ id, label, hint, children }: FormFieldProps) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {hint && (
        <span className="field-hint" id={`${id}-hint`}>
          {hint}
        </span>
      )}
      {children}
    </div>
  )
}
