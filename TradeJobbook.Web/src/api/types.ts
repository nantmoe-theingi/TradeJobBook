// TypeScript shapes of the TradeJobbook API's requests and responses.
// They mirror the API's DTOs in TradeJobbook.Api/Models and must be kept in step with them.
//
// Important: these types are checked only while writing code. They are removed when the app is built,
// so the browser does NOT check that real API responses match them. If the API changes a field,
// update these types too.

/** GUIDs are sent as strings in JSON. */
export type Id = string

/** Dates such as preferredServiceDate are sent as "yyyy-MM-dd". */
export type DateOnlyString = string

/** Timestamps such as createdAtUtc are sent as ISO 8601 strings in UTC. */
export type UtcDateTimeString = string

// ---- Signed-in user --------------------------------------------------------

/** Role names, matching the API's Roles constants. */
export type Role = 'BusinessOwner' | 'Administrator' | 'Technician'

export interface CurrentUserResponse {
  id: Id
  email: string
  displayName: string
  roles: Role[]
}

// ---- Customers -------------------------------------------------------------

export interface CustomerResponse {
  id: Id
  firstName: string | null
  lastName: string | null
  companyName: string | null
  phone: string | null
  email: string | null
  notes: string | null
  createdAtUtc: UtcDateTimeString
}

export interface RegisterCustomerRequest {
  firstName?: string | null
  lastName?: string | null
  companyName?: string | null
  phone?: string | null
  email?: string | null
  notes?: string | null
}

// ---- Properties ------------------------------------------------------------

export interface PropertyResponse {
  id: Id
  customerId: Id
  streetAddress: string
  suburb: string | null
  city: string
  postcode: string | null
  accessNotes: string | null
  createdAtUtc: UtcDateTimeString
}

export interface RegisterPropertyRequest {
  streetAddress: string
  suburb?: string | null
  city: string
  postcode?: string | null
  accessNotes?: string | null
}

// ---- Trade types and service categories -------------------------------------

export interface TradeTypeResponse {
  id: Id
  name: string
}

export interface ServiceCategoryResponse {
  id: Id
  tradeTypeId: Id
  name: string
}

// ---- Service requests ------------------------------------------------------

export type ServiceRequestPriority = 'Low' | 'Normal' | 'High' | 'Urgent'

export type ServiceRequestSource = 'Phone' | 'Email'

export type ServiceRequestStatus = 'New'

/** Values the form collects; sent to the API as multipart/form-data. */
export interface CreateServiceRequestInput {
  customerId: Id
  propertyId: Id
  tradeTypeId: Id
  serviceCategoryId: Id
  title: string
  description: string
  priority: ServiceRequestPriority
  source: ServiceRequestSource
  preferredServiceDate: DateOnlyString | null
  photos: File[]
}

export interface ServiceRequestAttachmentResponse {
  id: Id
  originalFileName: string
  contentType: string
  fileSizeBytes: number
  uploadedAtUtc: UtcDateTimeString
}

export interface ServiceRequestResponse {
  id: Id
  referenceNumber: string
  customerId: Id
  propertyId: Id
  tradeTypeId: Id
  serviceCategoryId: Id
  title: string
  description: string
  priority: ServiceRequestPriority
  source: ServiceRequestSource
  preferredServiceDate: DateOnlyString | null
  status: ServiceRequestStatus
  createdAtUtc: UtcDateTimeString
  attachments: ServiceRequestAttachmentResponse[]
}
