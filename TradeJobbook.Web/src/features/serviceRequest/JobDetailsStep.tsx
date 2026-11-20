import { useEffect, useState } from 'react'
import { listServiceCategories, listTradeTypes } from '../../api/tradeTypes.ts'
import type { Id, ServiceCategoryResponse, TradeTypeResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { formatDateOnly } from '../../utils/newZealandDate.ts'
import { DESCRIPTION_MAX_LENGTH, TITLE_MAX_LENGTH, priorities, sources } from './jobDetails.ts'
import type { JobDetails } from './jobDetails.ts'

type TradeTypesResult = { status: 'done'; tradeTypes: TradeTypeResponse[] } | { status: 'error'; message: string }

/** Categories loaded for one trade type. While none matches the current trade type, they are loading. */
type CategoriesResult =
  | { tradeTypeId: Id; status: 'done'; categories: ServiceCategoryResponse[] }
  | { tradeTypeId: Id; status: 'error'; message: string }

interface JobDetailsStepProps {
  value: JobDetails
  onChange: (value: JobDetails) => void
  /** Today's date in New Zealand ("yyyy-MM-dd"), the earliest allowed preferred date. */
  today: string
}

/** Scenario 1, steps 3–7: trade type, service category, title and description, priority, and preferred date. */
export function JobDetailsStep({ value, onChange, today }: JobDetailsStepProps) {
  const [tradeTypesResult, setTradeTypesResult] = useState<TradeTypesResult | null>(null)
  const [tradeTypesReloadCount, setTradeTypesReloadCount] = useState(0)
  const [categoriesResult, setCategoriesResult] = useState<CategoriesResult | null>(null)
  const [categoriesReloadCount, setCategoriesReloadCount] = useState(0)

  const tradeTypeId = value.tradeType?.id ?? null
  const categories = tradeTypeId !== null && categoriesResult?.tradeTypeId === tradeTypeId ? categoriesResult : null

  useEffect(() => {
    const controller = new AbortController()

    listTradeTypes(controller.signal).then(
      (tradeTypes) => setTradeTypesResult({ status: 'done', tradeTypes }),
      (error: unknown) => {
        if (!controller.signal.aborted) {
          setTradeTypesResult({ status: 'error', message: toErrorMessage(error) })
        }
      },
    )

    return () => controller.abort()
  }, [tradeTypesReloadCount])

  useEffect(() => {
    if (tradeTypeId === null) {
      return
    }

    const controller = new AbortController()

    listServiceCategories(tradeTypeId, controller.signal).then(
      (loaded) => setCategoriesResult({ tradeTypeId, status: 'done', categories: loaded }),
      (error: unknown) => {
        if (!controller.signal.aborted) {
          setCategoriesResult({ tradeTypeId, status: 'error', message: toErrorMessage(error) })
        }
      },
    )

    return () => controller.abort()
  }, [tradeTypeId, categoriesReloadCount])

  const update = (changes: Partial<JobDetails>) => onChange({ ...value, ...changes })

  // A category belongs to one trade type, so changing the trade type clears the chosen category.
  function handleTradeTypeChange(id: string) {
    const tradeType = tradeTypesResult?.status === 'done' ? tradeTypesResult.tradeTypes.find((t) => t.id === id) ?? null : null

    if (tradeType?.id !== value.tradeType?.id) {
      update({ tradeType, serviceCategory: null })
    }
  }

  function handleCategoryChange(id: string) {
    const category = categories?.status === 'done' ? categories.categories.find((c) => c.id === id) ?? null : null
    update({ serviceCategory: category })
  }

  const dateIsInPast = value.preferredServiceDate !== '' && value.preferredServiceDate < today

  return (
    <div className="card">
      {/* Trade type and category */}
      <div className="field-row">
        <FormField id="job-trade-type" label="Trade type">
          {tradeTypesResult === null && <p className="status-text">Loading trade types…</p>}
          {tradeTypesResult?.status === 'error' && (
            <>
              <ErrorMessage message={tradeTypesResult.message} />
              <button
                type="button"
                className="button button-secondary"
                onClick={() => {
                  setTradeTypesResult(null)
                  setTradeTypesReloadCount((count) => count + 1)
                }}
              >
                Try again
              </button>
            </>
          )}
          {tradeTypesResult?.status === 'done' && (
            <select id="job-trade-type" value={value.tradeType?.id ?? ''} onChange={(event) => handleTradeTypeChange(event.target.value)}>
              <option value="">Select a trade type</option>
              {tradeTypesResult.tradeTypes.map((tradeType) => (
                <option key={tradeType.id} value={tradeType.id}>
                  {tradeType.name}
                </option>
              ))}
            </select>
          )}
        </FormField>

        <FormField id="job-category" label="Service category">
          {tradeTypeId === null && (
            <select id="job-category" disabled value="">
              <option value="">Select a trade type first</option>
            </select>
          )}
          {tradeTypeId !== null && categories === null && <p className="status-text">Loading categories…</p>}
          {categories?.status === 'error' && (
            <>
              <ErrorMessage message={categories.message} />
              <button
                type="button"
                className="button button-secondary"
                onClick={() => {
                  setCategoriesResult(null)
                  setCategoriesReloadCount((count) => count + 1)
                }}
              >
                Try again
              </button>
            </>
          )}
          {categories?.status === 'done' && categories.categories.length === 0 && (
            <p className="status-text">No active categories for this trade type.</p>
          )}
          {categories?.status === 'done' && categories.categories.length > 0 && (
            <select id="job-category" value={value.serviceCategory?.id ?? ''} onChange={(event) => handleCategoryChange(event.target.value)}>
              <option value="">Select a category</option>
              {categories.categories.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </select>
          )}
        </FormField>
      </div>

      {/* Title and description */}
      <FormField id="job-title" label="Title" hint={`Short summary, e.g. “Blocked kitchen sink”. ${value.title.length} / ${TITLE_MAX_LENGTH}`}>
        <input
          id="job-title"
          value={value.title}
          onChange={(event) => update({ title: event.target.value })}
          maxLength={TITLE_MAX_LENGTH}
          autoComplete="off"
          aria-describedby="job-title-hint"
        />
      </FormField>

      <FormField id="job-description" label="Description" hint={`What the customer reported. ${value.description.length} / ${DESCRIPTION_MAX_LENGTH}`}>
        <textarea
          id="job-description"
          value={value.description}
          onChange={(event) => update({ description: event.target.value })}
          maxLength={DESCRIPTION_MAX_LENGTH}
          rows={5}
          aria-describedby="job-description-hint"
        />
      </FormField>

      {/* Priority and source */}
      <div className="field-row">
        <fieldset className="choice-group">
          <legend>Priority</legend>
          {priorities.map((priority) => (
            <label key={priority} className="choice">
              <input
                type="radio"
                name="job-priority"
                value={priority}
                checked={value.priority === priority}
                onChange={() => update({ priority })}
              />
              {priority}
            </label>
          ))}
        </fieldset>

        <fieldset className="choice-group">
          <legend>Received by</legend>
          {sources.map((source) => (
            <label key={source} className="choice">
              <input
                type="radio"
                name="job-source"
                value={source}
                checked={value.source === source}
                onChange={() => update({ source })}
              />
              {source}
            </label>
          ))}
        </fieldset>
      </div>

      {/* Preferred date */}
      <FormField id="job-preferred-date" label="Preferred service date" hint={`Optional. Today in New Zealand is ${formatDateOnly(today)}.`}>
        <input
          id="job-preferred-date"
          type="date"
          value={value.preferredServiceDate}
          min={today}
          onChange={(event) => update({ preferredServiceDate: event.target.value })}
          aria-describedby="job-preferred-date-hint"
          aria-invalid={dateIsInPast || undefined}
        />
      </FormField>
      {dateIsInPast && <ErrorMessage message="The preferred service date cannot be in the past (New Zealand time)." />}
    </div>
  )
}
