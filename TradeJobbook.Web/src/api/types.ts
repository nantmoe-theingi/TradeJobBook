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
  /** True after signing in with a temporary password: the user must change it before doing anything else. */
  passwordChangeRequired: boolean
}

export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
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

export type ServiceRequestStatus = 'New' | 'Reviewed' | 'Converted'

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

// ---- Shared pieces of request and work order details -------------------------

export interface CustomerSummaryResponse {
  id: Id
  name: string
  phone: string | null
  email: string | null
}

export interface PropertySummaryResponse {
  id: Id
  address: string
  accessNotes: string | null
}

/** A trade type or service category by ID and name (it may since have been deactivated). */
export interface NamedReferenceResponse {
  id: Id
  name: string
}

// ---- Request inbox and review (Scenario 2) -----------------------------------

export interface ServiceRequestSummaryResponse {
  id: Id
  referenceNumber: string
  status: ServiceRequestStatus
  priority: ServiceRequestPriority
  title: string
  customerName: string
  propertyAddress: string
  tradeTypeName: string
  serviceCategoryName: string
  preferredServiceDate: DateOnlyString | null
  attachmentCount: number
  createdAtUtc: UtcDateTimeString
}

export interface ServiceRequestDetailsResponse {
  id: Id
  referenceNumber: string
  status: ServiceRequestStatus
  priority: ServiceRequestPriority
  source: ServiceRequestSource
  title: string
  description: string
  preferredServiceDate: DateOnlyString | null
  createdAtUtc: UtcDateTimeString
  customer: CustomerSummaryResponse
  property: PropertySummaryResponse
  tradeType: NamedReferenceResponse
  serviceCategory: NamedReferenceResponse
  attachments: ServiceRequestAttachmentResponse[]
  review: { reviewedAtUtc: UtcDateTimeString; reviewedByUserId: Id; reviewedByName: string; note: string | null } | null
  conversion: {
    convertedAtUtc: UtcDateTimeString
    convertedByUserId: Id
    convertedByName: string
    workOrderId: Id
    workOrderReferenceNumber: string
  } | null
}

/** Corrections made when converting; anything left out is taken from the request (estimate: 60 minutes). */
export interface ConvertServiceRequestRequest {
  tradeTypeId?: Id
  serviceCategoryId?: Id
  priority?: ServiceRequestPriority
  title?: string
  description?: string
  estimatedDurationMinutes?: number
}

// ---- Work orders and appointments -------------------------------------------

export type WorkOrderStatus = 'Draft' | 'Scheduled' | 'InProgress' | 'OnHold' | 'Completed'

/** How a completed visit ended. */
export type AppointmentOutcome = 'JobCompleted' | 'NeedsAnotherVisit'

export interface WorkOrderSummaryResponse {
  id: Id
  referenceNumber: string
  status: WorkOrderStatus
  priority: ServiceRequestPriority
  title: string
  customerName: string
  propertyAddress: string
  tradeTypeName: string
  serviceCategoryName: string
  estimatedDurationMinutes: number
  createdAtUtc: UtcDateTimeString
  /** The scheduled visit's technician and times, or else the latest completed visit's; null if never visited. */
  technicianName: string | null
  appointmentStartUtc: UtcDateTimeString | null
  appointmentEndUtc: UtcDateTimeString | null
}

export interface AppointmentResponse {
  id: Id
  technicianId: Id
  technicianName: string
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  durationMinutes: number
  status: 'Scheduled' | 'Cancelled' | 'Completed'
  createdAtUtc: UtcDateTimeString
  createdByUserId: Id
  createdByName: string
  cancelledAtUtc: UtcDateTimeString | null
  cancelledByUserId: Id | null
  cancelledByName: string | null
  cancellationReason: string | null
  /** Set once the visit is completed. */
  outcome: AppointmentOutcome | null
  /** Why another visit is needed. */
  outcomeReason: string | null
  completedAtUtc: UtcDateTimeString | null
  completedByUserId: Id | null
  completedByName: string | null
}

/** What the technicians recorded across every visit (office view). */
export interface WorkDoneResponse {
  startedAtUtc: UtcDateTimeString | null
  startedByName: string | null
  completedAtUtc: UtcDateTimeString | null
  completedByName: string | null
  completionSummary: string | null
  totalLabourMinutes: number
  labour: { id: Id; appointmentId: Id; startUtc: UtcDateTimeString; endUtc: UtcDateTimeString; note: string | null; recordedByName: string; createdAtUtc: UtcDateTimeString }[]
  materials: { id: Id; appointmentId: Id; description: string; quantity: number; unit: string; recordedByName: string; createdAtUtc: UtcDateTimeString }[]
  notes: { id: Id; appointmentId: Id; text: string; recordedByName: string; createdAtUtc: UtcDateTimeString }[]
  photos: { id: Id; appointmentId: Id; originalFileName: string; contentType: string; fileSizeBytes: number; caption: string | null; recordedByName: string; createdAtUtc: UtcDateTimeString }[]
}

export interface WorkOrderStatusChangeResponse {
  fromStatus: WorkOrderStatus | null
  toStatus: WorkOrderStatus
  changedAtUtc: UtcDateTimeString
  changedByUserId: Id
  changedByName: string
  note: string | null
}

export interface WorkOrderResponse {
  id: Id
  referenceNumber: string
  status: WorkOrderStatus
  priority: ServiceRequestPriority
  title: string
  description: string
  estimatedDurationMinutes: number
  tradeType: NamedReferenceResponse
  serviceCategory: NamedReferenceResponse
  customer: CustomerSummaryResponse
  property: PropertySummaryResponse
  serviceRequestId: Id
  serviceRequestReferenceNumber: string
  createdAtUtc: UtcDateTimeString
  createdByUserId: Id
  createdByName: string
  /** Changes on every save; sent back with an edit so a stale form can't overwrite newer changes. */
  rowVersion: number
  statusHistory: WorkOrderStatusChangeResponse[]
  /** The scheduled visit (also while the job is in progress); null otherwise. */
  appointment: AppointmentResponse | null
  cancelledAppointments: AppointmentResponse[]
  /** Visits that happened, newest first, each with its outcome. */
  completedAppointments: AppointmentResponse[]
  workDone: WorkDoneResponse
}

export interface EditWorkOrderRequest {
  tradeTypeId: Id
  serviceCategoryId: Id
  priority: ServiceRequestPriority
  title: string
  description: string
  estimatedDurationMinutes: number
  rowVersion: number
}

export type UnavailableReason = 'Inactive' | 'NotQualified' | 'OutsideWorkingHours' | 'OnTimeOff' | 'OverlappingAppointment'

export interface TechnicianOptionsResponse {
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  durationMinutes: number
  technicians: { technicianId: Id; displayName: string; isAvailable: boolean; unavailableReasons: UnavailableReason[] }[]
}

export interface ScheduleAppointmentRequest {
  technicianId: Id
  /** ISO 8601 with offset or "Z". */
  start: string
  durationMinutes?: number
}

export interface RescheduleAppointmentRequest extends ScheduleAppointmentRequest {
  reason?: string
}

// ---- Weekly schedule ---------------------------------------------------------

export type DayOfWeekName = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'

/** "HH:mm:ss" New Zealand wall-clock time. */
export type TimeOfDayString = string

export interface WorkingHoursResponse {
  dayOfWeek: DayOfWeekName
  startTime: TimeOfDayString
  endTime: TimeOfDayString
}

export interface CalendarAppointmentResponse {
  appointmentId: Id
  workOrderId: Id
  workOrderReferenceNumber: string
  title: string
  priority: ServiceRequestPriority
  serviceCategoryName: string
  customerName: string
  propertyAddress: string
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  appointmentStatus: 'Scheduled' | 'Completed'
  outcome: AppointmentOutcome | null
  /** Where the job now stands, e.g. InProgress on a still-Scheduled booking. */
  workOrderStatus: WorkOrderStatus
}

export interface TechnicianWeekResponse {
  technicianId: Id
  displayName: string
  isActive: boolean
  workingHours: WorkingHoursResponse[]
  timeOff: { id: Id; startUtc: UtcDateTimeString; endUtc: UtcDateTimeString }[]
  appointments: CalendarAppointmentResponse[]
}

export interface WeekScheduleResponse {
  weekStart: DateOnlyString
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  days: DateOnlyString[]
  technicians: TechnicianWeekResponse[]
}

// ---- Technicians -------------------------------------------------------------

export interface TechnicianSummaryResponse {
  id: Id
  displayName: string
  email: string
  phone: string | null
  isActive: boolean
  serviceCategoryIds: Id[]
}

export interface TimeOffResponse {
  id: Id
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  reason: string
}

export interface TechnicianResponse {
  id: Id
  displayName: string
  email: string
  phone: string | null
  isActive: boolean
  createdAtUtc: UtcDateTimeString
  serviceCategoryIds: Id[]
  workingHours: WorkingHoursResponse[]
  /** Only entries that have not yet ended. */
  timeOff: TimeOffResponse[]
}

export interface CreateTechnicianRequest {
  email: string
  displayName: string
  phone: string | null
}

/** Shown once, then discarded: never stored anywhere in the browser. */
export interface CreatedTechnicianResponse {
  technician: TechnicianResponse
  temporaryPassword: string
}

export interface WorkingHoursDayRequest {
  dayOfWeek: DayOfWeekName
  /** "HH:mm". */
  startTime: string
  endTime: string
}

// ---- My jobs (technicians) ----------------------------------------------------

/** One of the signed-in technician's own scheduled appointments. The customer's email isn't included. */
export interface MyJobResponse {
  appointmentId: Id
  workOrderReferenceNumber: string
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  title: string
  description: string
  priority: ServiceRequestPriority
  tradeTypeName: string
  serviceCategoryName: string
  customerName: string
  customerPhone: string | null
  propertyAddress: string
  accessNotes: string | null
  /** Scheduled (the current visit) or Completed (a visit that happened). */
  appointmentStatus: 'Scheduled' | 'Completed'
  outcome: AppointmentOutcome | null
  outcomeReason: string | null
  /** On a completed visit, the job as that visit left it (never what happened later). */
  workOrderStatus: WorkOrderStatus
  completionSummary: string | null
}

/** A labour entry; isOwn means the viewer recorded it and may change it. */
export interface LabourRecordResponse {
  id: Id
  appointmentId: Id
  startUtc: UtcDateTimeString
  endUtc: UtcDateTimeString
  note: string | null
  recordedByName: string
  createdAtUtc: UtcDateTimeString
  isOwn: boolean
}

export interface MaterialRecordResponse {
  id: Id
  appointmentId: Id
  description: string
  quantity: number
  unit: string
  recordedByName: string
  createdAtUtc: UtcDateTimeString
  isOwn: boolean
}

/** Notes are append-only. */
export interface NoteRecordResponse {
  id: Id
  appointmentId: Id
  text: string
  recordedByName: string
  createdAtUtc: UtcDateTimeString
}

export interface PhotoRecordResponse {
  id: Id
  appointmentId: Id
  originalFileName: string
  contentType: string
  fileSizeBytes: number
  caption: string | null
  recordedByName: string
  createdAtUtc: UtcDateTimeString
  isOwn: boolean
}

/** A visit with the records the technician may see on it. */
export interface MyJobDetailsResponse extends MyJobResponse {
  labour: LabourRecordResponse[]
  materials: MaterialRecordResponse[]
  notes: NoteRecordResponse[]
  photos: PhotoRecordResponse[]
}

/** Jobs starting on New Zealand days from–to (inclusive), earliest first. */
export interface MyJobsResponse {
  from: DateOnlyString
  to: DateOnlyString
  jobs: MyJobResponse[]
}
