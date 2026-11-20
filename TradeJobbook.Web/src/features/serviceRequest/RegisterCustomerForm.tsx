import { useState } from 'react'
import type { FormEvent } from 'react'
import { registerCustomer } from '../../api/customers.ts'
import type { CustomerResponse, RegisterCustomerRequest } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { FormField } from '../../components/FormField.tsx'

interface RegisterCustomerFormProps {
  onRegistered: (customer: CustomerResponse) => void
  onCancel: () => void
}

type FormValues = Required<{ [K in keyof RegisterCustomerRequest]: string }>

const emptyForm: FormValues = { firstName: '', lastName: '', companyName: '', phone: '', email: '', notes: '' }

/** Blank inputs are sent as null so the API treats them as "not provided". */
function toRequest(values: FormValues): RegisterCustomerRequest {
  const orNull = (value: string) => (value.trim() === '' ? null : value)

  return {
    firstName: orNull(values.firstName),
    lastName: orNull(values.lastName),
    companyName: orNull(values.companyName),
    phone: orNull(values.phone),
    email: orNull(values.email),
    notes: orNull(values.notes),
  }
}

/**
 * Registers a new customer. The business rules (a full name or a company name, and a phone or email)
 * are enforced by the API; its message is shown here if a rule is not met.
 */
export function RegisterCustomerForm({ onRegistered, onCancel }: RegisterCustomerFormProps) {
  const [values, setValues] = useState<FormValues>(emptyForm)
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const update = (field: keyof FormValues) => (event: { target: { value: string } }) =>
    setValues((current) => ({ ...current, [field]: event.target.value }))

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSubmitting(true)
    setError(null)

    try {
      const customer = await registerCustomer(toRequest(values))
      onRegistered(customer)
    } catch (caught) {
      setError(toErrorMessage(caught))
      setSubmitting(false)
    }
  }

  return (
    <form className="card" onSubmit={handleSubmit} noValidate aria-labelledby="register-customer-heading">
      <h3 id="register-customer-heading">Register new customer</h3>
      <p className="field-hint">
        Enter a first and last name, a company name, or both, plus a phone number or email address.
      </p>

      <div className="field-row">
        <FormField id="customer-first-name" label="First name">
          <input id="customer-first-name" value={values.firstName} onChange={update('firstName')} maxLength={100} autoComplete="off" autoFocus />
        </FormField>
        <FormField id="customer-last-name" label="Last name">
          <input id="customer-last-name" value={values.lastName} onChange={update('lastName')} maxLength={100} autoComplete="off" />
        </FormField>
      </div>

      <FormField id="customer-company" label="Company name">
        <input id="customer-company" value={values.companyName} onChange={update('companyName')} maxLength={200} autoComplete="off" />
      </FormField>

      <div className="field-row">
        <FormField id="customer-phone" label="Phone">
          <input id="customer-phone" type="tel" value={values.phone} onChange={update('phone')} maxLength={30} autoComplete="off" />
        </FormField>
        <FormField id="customer-email" label="Email">
          <input id="customer-email" type="email" value={values.email} onChange={update('email')} maxLength={254} autoComplete="off" />
        </FormField>
      </div>

      <FormField id="customer-notes" label="Notes" hint="Optional">
        <textarea id="customer-notes" value={values.notes} onChange={update('notes')} maxLength={2000} rows={3} aria-describedby="customer-notes-hint" />
      </FormField>

      <ErrorMessage message={error} />

      <div className="actions">
        <button type="submit" className="button" disabled={submitting}>
          {submitting ? 'Registering…' : 'Register customer'}
        </button>
        <button type="button" className="button button-secondary" onClick={onCancel} disabled={submitting}>
          Cancel
        </button>
      </div>
    </form>
  )
}
