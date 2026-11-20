import { useEffect, useState } from 'react'
import { searchCustomers } from '../../api/customers.ts'
import type { CustomerResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { customerContact, customerName } from './customerDisplay.ts'
import { RegisterCustomerForm } from './RegisterCustomerForm.tsx'

/** Wait this long after the last keystroke before searching, to avoid a request per keystroke. */
const SEARCH_DELAY_MS = 300

/** The API returns at most this many matches. */
const MAX_RESULTS = 20

type SearchState =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'done'; term: string; results: CustomerResponse[] }
  | { status: 'error'; message: string }

interface CustomerStepProps {
  selectedCustomer: CustomerResponse | null
  onSelect: (customer: CustomerResponse | null) => void
}

/** Scenario 1, step 1: find an existing customer or register a new one. */
export function CustomerStep({ selectedCustomer, onSelect }: CustomerStepProps) {
  const [searchTerm, setSearchTerm] = useState('')
  const [lastSearch, setLastSearch] = useState<SearchState>({ status: 'idle' })
  const [registering, setRegistering] = useState(false)

  const trimmedTerm = searchTerm.trim()

  // An empty search box always shows nothing, whatever the last search returned.
  const search: SearchState = trimmedTerm === '' ? { status: 'idle' } : lastSearch

  useEffect(() => {
    const term = trimmedTerm

    if (term === '') {
      return
    }

    // Each new keystroke cancels the previous timer and any request still in flight,
    // so results always match the latest search text.
    const controller = new AbortController()
    const timer = setTimeout(async () => {
      setLastSearch({ status: 'loading' })
      try {
        const results = await searchCustomers(term, controller.signal)
        setLastSearch({ status: 'done', term, results })
      } catch (error) {
        if (!controller.signal.aborted) {
          setLastSearch({ status: 'error', message: toErrorMessage(error) })
        }
      }
    }, SEARCH_DELAY_MS)

    return () => {
      clearTimeout(timer)
      controller.abort()
    }
  }, [trimmedTerm])

  function handleRegistered(customer: CustomerResponse) {
    setRegistering(false)
    onSelect(customer)
  }

  if (selectedCustomer) {
    return (
      <section className="card selected-summary" aria-labelledby="selected-customer-heading">
        <h3 id="selected-customer-heading">Selected customer</h3>
        <p className="summary-name">{customerName(selectedCustomer)}</p>
        <p className="summary-detail">{customerContact(selectedCustomer)}</p>
        <div className="actions">
          <button type="button" className="button button-secondary" onClick={() => onSelect(null)}>
            Change customer
          </button>
        </div>
      </section>
    )
  }

  if (registering) {
    return <RegisterCustomerForm onRegistered={handleRegistered} onCancel={() => setRegistering(false)} />
  }

  return (
    <section className="card" aria-labelledby="find-customer-heading">
      <h3 id="find-customer-heading">Find customer</h3>

      <div className="field">
        <label htmlFor="customer-search">Search by name, company, phone, or email</label>
        <input
          id="customer-search"
          type="search"
          value={searchTerm}
          onChange={(event) => setSearchTerm(event.target.value)}
          placeholder="e.g. Smith, 021 555, jane@example.co.nz"
          autoComplete="off"
          autoFocus
        />
      </div>

      <div aria-live="polite">
        {search.status === 'loading' && <p className="status-text">Searching…</p>}

        {search.status === 'done' && search.results.length === 0 && (
          <p className="status-text">No customers found for “{search.term}”.</p>
        )}

        {search.status === 'done' && search.results.length === MAX_RESULTS && (
          <p className="status-text">Showing the first {MAX_RESULTS} matches. Type more to narrow the search.</p>
        )}
      </div>

      {search.status === 'error' && <ErrorMessage message={search.message} />}

      {search.status === 'done' && search.results.length > 0 && (
        <ul className="result-list" aria-label="Matching customers">
          {search.results.map((customer) => (
            <li key={customer.id}>
              <button type="button" className="result-item" onClick={() => onSelect(customer)}>
                <span className="result-name">{customerName(customer)}</span>
                <span className="result-detail">{customerContact(customer)}</span>
              </button>
            </li>
          ))}
        </ul>
      )}

      <div className="actions">
        <span className="status-text">Not found?</span>
        <button type="button" className="button button-secondary" onClick={() => setRegistering(true)}>
          Register new customer
        </button>
      </div>
    </section>
  )
}
