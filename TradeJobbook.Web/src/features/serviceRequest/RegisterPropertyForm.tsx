import { useState } from 'react'
import type { FormEvent } from 'react'
import { registerProperty } from '../../api/properties.ts'
import type { Id, PropertyResponse, RegisterPropertyRequest } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'

interface RegisterPropertyFormProps {
  customerId: Id
  onRegistered: (property: PropertyResponse) => void
  onCancel: () => void
}

interface FormValues {
  streetAddress: string
  suburb: string
  city: string
  postcode: string
  accessNotes: string
}

const emptyForm: FormValues = { streetAddress: '', suburb: '', city: '', postcode: '', accessNotes: '' }

/** Optional blank inputs are sent as null so the API treats them as "not provided". */
function toRequest(values: FormValues): RegisterPropertyRequest {
  const orNull = (value: string) => (value.trim() === '' ? null : value)

  return {
    streetAddress: values.streetAddress,
    suburb: orNull(values.suburb),
    city: values.city,
    postcode: orNull(values.postcode),
    accessNotes: orNull(values.accessNotes),
  }
}

/**
 * Registers a property for the selected customer. The rules (street and city required,
 * postcode four digits) are enforced by the API; its message is shown here if a rule is not met.
 */
export function RegisterPropertyForm({ customerId, onRegistered, onCancel }: RegisterPropertyFormProps) {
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
      const property = await registerProperty(customerId, toRequest(values))
      onRegistered(property)
    } catch (caught) {
      setError(toErrorMessage(caught))
      setSubmitting(false)
    }
  }

  return (
    <form className="card" onSubmit={handleSubmit} noValidate aria-labelledby="register-property-heading">
      <h3 id="register-property-heading">Add new property</h3>
      <p className="field-hint">Street address and city are required.</p>

      <FormField id="property-street" label="Street address">
        <input id="property-street" value={values.streetAddress} onChange={update('streetAddress')} maxLength={200} autoComplete="off" autoFocus />
      </FormField>

      <div className="field-row">
        <FormField id="property-suburb" label="Suburb">
          <input id="property-suburb" value={values.suburb} onChange={update('suburb')} maxLength={100} autoComplete="off" />
        </FormField>
        <FormField id="property-city" label="City">
          <input id="property-city" value={values.city} onChange={update('city')} maxLength={100} autoComplete="off" />
        </FormField>
        <FormField id="property-postcode" label="Postcode" hint="4 digits">
          <input
            id="property-postcode"
            value={values.postcode}
            onChange={update('postcode')}
            maxLength={4}
            inputMode="numeric"
            autoComplete="off"
            aria-describedby="property-postcode-hint"
          />
        </FormField>
      </div>

      <FormField id="property-access-notes" label="Access notes" hint="Optional, e.g. gate code, parking, dog on site">
        <textarea
          id="property-access-notes"
          value={values.accessNotes}
          onChange={update('accessNotes')}
          maxLength={1000}
          rows={3}
          aria-describedby="property-access-notes-hint"
        />
      </FormField>

      <ErrorMessage message={error} />

      <div className="actions">
        <button type="submit" className="button" disabled={submitting}>
          {submitting ? 'Adding…' : 'Add property'}
        </button>
        <button type="button" className="button button-secondary" onClick={onCancel} disabled={submitting}>
          Cancel
        </button>
      </div>
    </form>
  )
}
