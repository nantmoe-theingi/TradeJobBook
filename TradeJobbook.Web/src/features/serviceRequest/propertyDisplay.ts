import type { PropertyResponse } from '../../api/types.ts'

/** "22 Queen Street, Auckland Central, Auckland 1010", leaving out any parts that are missing. */
export function propertyAddress(property: PropertyResponse): string {
  const cityAndPostcode = [property.city, property.postcode].filter(Boolean).join(' ')

  return [property.streetAddress, property.suburb, cityAndPostcode].filter(Boolean).join(', ')
}
