import { useEffect, useState } from 'react'
import { listProperties } from '../../api/properties.ts'
import type { Id, PropertyResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { propertyAddress } from './propertyDisplay.ts'
import { RegisterPropertyForm } from './RegisterPropertyForm.tsx'

/** The result of loading one customer's properties. While none matches the current customer, it is loading. */
type LoadResult =
  | { customerId: Id; status: 'done'; properties: PropertyResponse[] }
  | { customerId: Id; status: 'error'; message: string }

interface PropertyStepProps {
  customerId: Id
  selectedProperty: PropertyResponse | null
  onSelect: (property: PropertyResponse | null) => void
}

/** Scenario 1, step 2: select one of the customer's properties or register a new one. */
export function PropertyStep({ customerId, selectedProperty, onSelect }: PropertyStepProps) {
  const [loadResult, setLoadResult] = useState<LoadResult | null>(null)
  const [reloadCount, setReloadCount] = useState(0)
  const [registering, setRegistering] = useState(false)

  // A result for a different customer (or none yet) means this customer's properties are still loading.
  const current = loadResult?.customerId === customerId ? loadResult : null

  useEffect(() => {
    const controller = new AbortController()

    listProperties(customerId, controller.signal).then(
      (properties) => setLoadResult({ customerId, status: 'done', properties }),
      (error: unknown) => {
        if (!controller.signal.aborted) {
          setLoadResult({ customerId, status: 'error', message: toErrorMessage(error) })
        }
      },
    )

    return () => controller.abort()
  }, [customerId, reloadCount])

  function retry() {
    setLoadResult(null)
    setReloadCount((count) => count + 1)
  }

  function handleRegistered(property: PropertyResponse) {
    // Add it to the list already shown, kept in the same street order the API uses.
    setLoadResult((previous) =>
      previous?.status === 'done' && previous.customerId === customerId
        ? {
            ...previous,
            properties: [...previous.properties, property].sort((a, b) => a.streetAddress.localeCompare(b.streetAddress)),
          }
        : previous,
    )
    setRegistering(false)
    onSelect(property)
  }

  if (selectedProperty) {
    return (
      <section className="card selected-summary" aria-labelledby="selected-property-heading">
        <h3 id="selected-property-heading">Selected property</h3>
        <p className="summary-name">{propertyAddress(selectedProperty)}</p>
        {selectedProperty.accessNotes && <p className="summary-detail">Access: {selectedProperty.accessNotes}</p>}
        <div className="actions">
          <button type="button" className="button button-secondary" onClick={() => onSelect(null)}>
            Change property
          </button>
        </div>
      </section>
    )
  }

  if (registering) {
    return (
      <RegisterPropertyForm customerId={customerId} onRegistered={handleRegistered} onCancel={() => setRegistering(false)} />
    )
  }

  return (
    <section className="card" aria-labelledby="customer-properties-heading">
      <h3 id="customer-properties-heading">Customer's properties</h3>

      <div aria-live="polite">
        {current === null && <p className="status-text">Loading properties…</p>}

        {current?.status === 'done' && current.properties.length === 0 && (
          <p className="status-text">No properties recorded for this customer yet.</p>
        )}
      </div>

      {current?.status === 'error' && (
        <>
          <ErrorMessage message={current.message} />
          <button type="button" className="button button-secondary" onClick={retry}>
            Try again
          </button>
        </>
      )}

      {current?.status === 'done' && current.properties.length > 0 && (
        <ul className="result-list" aria-label="Customer's properties">
          {current.properties.map((property) => (
            <li key={property.id}>
              <button type="button" className="result-item" onClick={() => onSelect(property)}>
                <span className="result-name">{propertyAddress(property)}</span>
                {property.accessNotes && <span className="result-detail">Access: {property.accessNotes}</span>}
              </button>
            </li>
          ))}
        </ul>
      )}

      <div className="actions">
        <span className="status-text">Not listed?</span>
        <button type="button" className="button button-secondary" onClick={() => setRegistering(true)}>
          Add new property
        </button>
      </div>
    </section>
  )
}
