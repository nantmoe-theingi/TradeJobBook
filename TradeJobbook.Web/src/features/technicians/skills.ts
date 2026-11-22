import type { Id } from '../../api/types.ts'

/** Whether all, some or none of a trade's categories are selected (drives the "Select all" checkbox per trade). */
export function tradeSelection(selected: ReadonlySet<Id>, tradeCategoryIds: Id[]): 'all' | 'some' | 'none' {
  const count = tradeCategoryIds.filter((id) => selected.has(id)).length
  if (count === 0) return 'none'
  return count === tradeCategoryIds.length ? 'all' : 'some'
}

/** Selects or clears every category of one trade, leaving other trades' skills alone. */
export function setTradeSelected(selected: ReadonlySet<Id>, tradeCategoryIds: Id[], select: boolean): Set<Id> {
  const next = new Set(selected)
  for (const id of tradeCategoryIds) {
    if (select) next.add(id)
    else next.delete(id)
  }
  return next
}

/** Selects or clears one category. */
export function toggleSkill(selected: ReadonlySet<Id>, categoryId: Id): Set<Id> {
  const next = new Set(selected)
  if (next.has(categoryId)) next.delete(categoryId)
  else next.add(categoryId)
  return next
}
