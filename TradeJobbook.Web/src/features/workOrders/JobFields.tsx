import { useEffect, useState } from 'react'
import { listServiceCategories, listTradeTypes } from '../../api/tradeTypes.ts'
import type { Id, NamedReferenceResponse, ServiceCategoryResponse, TradeTypeResponse } from '../../api/types.ts'
import { ErrorMessage } from '../../components/ErrorMessage.tsx'
import { FormField } from '../../components/FormField.tsx'
import { toErrorMessage } from '../../components/toErrorMessage.ts'
import { durationOptions, formatDuration } from '../../utils/newZealandTime.ts'
import { DESCRIPTION_MAX_LENGTH, TITLE_MAX_LENGTH, priorities } from '../serviceRequest/jobDetails.ts'
import type { JobFieldsValue } from './jobFields.ts'


interface JobFieldsProps {
  idPrefix: string
  value: JobFieldsValue
  onChange: (value: JobFieldsValue) => void
  /** The current trade type and category, shown even if they have since been deactivated. */
  current: { tradeType: NamedReferenceResponse; serviceCategory: NamedReferenceResponse }
}

/** Trade type, service category, priority, title, description and estimated duration. */
export function JobFields({ idPrefix, value, onChange, current }: JobFieldsProps) {
  const [tradeTypes, setTradeTypes] = useState<TradeTypeResponse[] | null>(null)
  const [categories, setCategories] = useState<{ tradeTypeId: Id; list: ServiceCategoryResponse[] } | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    listTradeTypes(controller.signal).then(setTradeTypes, (caught: unknown) => {
      if (!controller.signal.aborted) setError(toErrorMessage(caught))
    })
    return () => controller.abort()
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    listServiceCategories(value.tradeTypeId, controller.signal).then(
      (list) => setCategories({ tradeTypeId: value.tradeTypeId, list }),
      (caught: unknown) => {
        if (!controller.signal.aborted) setError(toErrorMessage(caught))
      },
    )
    return () => controller.abort()
  }, [value.tradeTypeId])

  const update = (changes: Partial<JobFieldsValue>) => onChange({ ...value, ...changes })
  const categoryList = categories?.tradeTypeId === value.tradeTypeId ? categories.list : null

  // A trade type or category deactivated since the job was recorded isn't offered, but stays visible so nobody is
  // surprised; saving with it is refused by the API with a clear message.
  const tradeTypeOptions = withCurrent(tradeTypes ?? [], current.tradeType, value.tradeTypeId)
  const categoryOptions = withCurrent(categoryList ?? [], current.serviceCategory, value.serviceCategoryId)

  return (
    <>
      <ErrorMessage message={error} />
      <div className="field-row">
        <FormField id={`${idPrefix}-trade`} label="Trade type">
          <select
            id={`${idPrefix}-trade`}
            value={value.tradeTypeId}
            onChange={(event) => update({ tradeTypeId: event.target.value, serviceCategoryId: '' })}
          >
            {tradeTypeOptions.map((option) => (
              <option key={option.id} value={option.id}>
                {option.name}
              </option>
            ))}
          </select>
        </FormField>

        <FormField id={`${idPrefix}-category`} label="Service category">
          <select
            id={`${idPrefix}-category`}
            value={value.serviceCategoryId}
            onChange={(event) => update({ serviceCategoryId: event.target.value })}
            disabled={categoryList === null}
          >
            <option value="">{categoryList === null ? 'Loading…' : 'Select a category'}</option>
            {categoryOptions.map((option) => (
              <option key={option.id} value={option.id}>
                {option.name}
              </option>
            ))}
          </select>
        </FormField>
      </div>

      <div className="field-row">
        <fieldset className="choice-group">
          <legend>Priority</legend>
          {priorities.map((priority) => (
            <label key={priority} className="choice">
              <input
                type="radio"
                name={`${idPrefix}-priority`}
                checked={value.priority === priority}
                onChange={() => update({ priority })}
              />
              {priority}
            </label>
          ))}
        </fieldset>

        <FormField id={`${idPrefix}-duration`} label="Estimated duration">
          <select
            id={`${idPrefix}-duration`}
            value={value.estimatedDurationMinutes}
            onChange={(event) => update({ estimatedDurationMinutes: Number(event.target.value) })}
          >
            {durationOptions().map((minutes) => (
              <option key={minutes} value={minutes}>
                {formatDuration(minutes)}
              </option>
            ))}
          </select>
        </FormField>
      </div>

      <FormField id={`${idPrefix}-title`} label="Title" hint={`${value.title.length} / ${TITLE_MAX_LENGTH}`}>
        <input
          id={`${idPrefix}-title`}
          value={value.title}
          maxLength={TITLE_MAX_LENGTH}
          onChange={(event) => update({ title: event.target.value })}
          aria-describedby={`${idPrefix}-title-hint`}
        />
      </FormField>

      <FormField id={`${idPrefix}-description`} label="Description" hint={`${value.description.length} / ${DESCRIPTION_MAX_LENGTH}`}>
        <textarea
          id={`${idPrefix}-description`}
          value={value.description}
          rows={5}
          maxLength={DESCRIPTION_MAX_LENGTH}
          onChange={(event) => update({ description: event.target.value })}
          aria-describedby={`${idPrefix}-description-hint`}
        />
      </FormField>
    </>
  )
}

function withCurrent(options: NamedReferenceResponse[], current: NamedReferenceResponse, selectedId: Id): NamedReferenceResponse[] {
  return selectedId === current.id && !options.some((option) => option.id === current.id)
    ? [{ id: current.id, name: `${current.name} (no longer active)` }, ...options]
    : options
}
