# TradeJobbook – Project Instructions

## 1. Project Overview

TradeJobbook is a Field Service and Technician Management Platform designed for small plumbing and electrical businesses in Auckland, New Zealand.

The initial target business is a small trade services company with:
- 1 Business Owner
- 1 Administrator
- 4 Technicians
- Approximately 20–30 service requests per week

The platform aims to replace disconnected spreadsheets, phone calls, text messages and paper-based processes with one centralised system.

### Business scenarios

Five scenarios from the Business Scenario & UI Blueprint drive the requirements. Build them one at a time.

| # | Scenario | Expected outcome | Status |
|---|---|---|---|
| 1 | Record a customer's service request | The request is saved with a unique reference and status `New` | Complete (detailed in section 7) |
| 2 | Assign a technician | A qualified, available technician is assigned with no overlapping appointments; the work order becomes `Scheduled` | Complete (detailed in section 7) |
| 3 | Technician completes the job | Only the assigned technician records the work, materials, photos and labour time; the work order becomes `Completed` and its history is saved | Complete (detailed in section 7) |
| 4 | Owner checks job profitability | The Business Owner can review revenue, costs and gross profit for completed jobs | Design approved, not yet built (detailed in section 7) |
| 5 | Repeat service for equipment | Service history is kept against the customer's property and equipment, so later visits can see earlier work | Planned |

Converting a reviewed request into a work order is part of the work order module, delivered with Scenario 2.

Authentication is a cross-cutting capability rather than a scenario: each person signs in with an individual account, and access depends on their role (see section 2). Sign-in, sessions, role-based access, first-owner setup, Technician accounts created by Business Owners and Administrators (with server-generated temporary passwords that must be changed at first sign-in), and changing your own password are in place. Creating Administrator accounts, role changes, email password reset, and multi-factor authentication (MFA) are future work.

Accountability is also cross-cutting: record who performed important actions and when, especially technician assignments, appointment changes, job status changes, and user or role changes. Scenario 2 records this in the `AuditEvents` table (technician accounts and profiles, password changes, work order edits), the work order status history, and who/when fields on service requests (review, conversion) and appointments (booking, cancellation). Scenario 3 adds who/when fields for starting and completing work orders, appointment outcomes and every work record, and audits changes and deletions of labour, materials and photo captions. Later scenarios extend the same approach.

## 2. Technology Stack

### Backend
- C#
- ASP.NET Core Web API
- .NET 10 LTS
- Entity Framework Core
- PostgreSQL
- ASP.NET Core Identity with secure cookie authentication for the browser app; JWT/OIDC for future non-browser clients
  - Browser sessions use an HttpOnly, Secure, SameSite=Strict session cookie (no tokens stored in JavaScript)
  - State-changing requests (POST, PUT, PATCH, DELETE) must carry an antiforgery (CSRF) token
  - Sessions end after 30 minutes idle (sliding) and 8 hours after sign-in at the latest (fixed, never extended)
  - Sign-in is rate limited per client IP, and accounts lock after repeated failed passwords
  - The first Business Owner is created with the one-off `create-owner` command, never from configuration
- xUnit for automated backend testing

### Frontend
- React
- TypeScript
- HTML and CSS

### Development Tools
- Visual Studio Code
- Claude Code
- Git and GitHub
- Docker
- Postman

### Future Deployment
- Cheapest or Free Cloud Server or Testing on Microsoft Azure
- GitHub Actions for CI/CD

## 3. Architecture

Use Clean Architecture principles with a Modular Monolith approach.

Keep responsibilities separated into:
- Domain
- Application
- Infrastructure
- API / Presentation

Do not introduce microservices into the initial MVP.

Keep business logic out of controllers and avoid unnecessary dependencies between layers.

## 4. MVP User Roles

1. Business Owner
2. Administrator
3. Technician

Customer self-service functionality is outside the initial MVP scope.

## 5. Core Business Modules

The planned modules include:

1. Customer Management
2. Property Management
3. Service Request Management
4. Work Order Management
5. Technician Management
6. Job Scheduling
7. Job Costing and Profitability
8. Property and Equipment Service History

Develop these modules incrementally. Do not attempt to build everything at once.

## 6. Trade Types

The system initially supports:

- Plumbing
- Electrical

Service categories must be configurable and linked to their respective trade types.

## 7. Initial Development Scenario

Start with Scenario 1: Customer Submits a Service Request.

The initial workflow includes:

1. Find or register a customer.
2. Select or register the customer's property.
3. Select a trade type.
4. Select a service category.
5. Enter the request title and description.
6. Set priority.
7. Optionally enter a preferred service date.
8. Optionally upload supporting photos.
9. Save the service request.
10. Generate a unique service request reference.

For the MVP, administrators enter requests received through phone or email. Do not build a customer self-service portal yet.

### Scenario 2: Administrator assigns a technician

Complete. Delivered in six approved steps: (1) domain and database; (2) technician accounts, profiles, temporary passwords and audit; (3) request review, conversion and work orders; (4) availability, appointments and the weekly schedule API; (5) office screens; (6) My jobs and documentation.

Statuses:
- Service request: `New` → `Reviewed` → `Converted`. Only `New` can be reviewed (optional note); only `Reviewed` can be converted. Record who reviewed and converted, and when.
- Work order: `Draft` → `Scheduled`; cancelling the appointment returns it to `Draft`. Every status change is saved in the work order status history with who and when. Scenario 3 adds `In progress`, `On hold` and `Completed`, and a later visit's cancellation returns to `On hold`.
- Later work: declining or cancelling requests, cancelling work orders, and the blueprint's `Cancelled` work order state. (`On hold` is part of Scenario 3.)

Work orders:
- Converting creates one work order per request (unique), with a `WO-` reference from its own PostgreSQL sequence. Trade type, category, priority, title and description may be corrected at conversion. The original service request is never changed.
- Business Owners and Administrators may edit a work order only while it is `Draft`, using a row version to prevent lost updates. A `Scheduled` work order cannot be edited: cancel the appointment, edit, then reschedule.

Technicians:
- Business Owners and Administrators add technicians. This creates the Technician account and profile together, with default hours Monday–Friday 08:00–17:00 NZ time (one block per day). Creating administrators, role changes, email password reset and MFA remain future work.
- Skills are service categories, with a select-all-by-trade shortcut. Availability is weekly working hours plus time off.
- Temporary passwords (on creation, or regenerated for active Technician accounts only) are generated on the server and shown once. They are never logged, cached (`Cache-Control: no-store`), stored outside the password hash, or kept in the browser beyond the dialog. The API blocks every endpoint except sign-out, current user, antiforgery and change password until the password is changed. Changing it must not extend the 8-hour session limit. Regenerating clears the technician's lockout and ends existing sessions.
- Deactivated technicians cannot sign in; they get the normal generic failure message. Deactivation and password regeneration end existing sessions within the five-minute security-stamp window.

Scheduling rules:
- A technician is available only if active, qualified for the work order's category, within working hours for the whole slot, not on time off, and free of overlapping scheduled appointments. These are hard rules: no outside-hours override and no automatic travel buffer. Back-to-back appointments are allowed.
- One scheduled appointment per work order. The work order's estimated duration defaults to 60 minutes and is offered as the appointment duration. The estimate must be 15–600 minutes in 15-minute increments, whether set during conversion or a `Draft` edit.
- Appointments last 15–600 minutes in 15-minute increments, start in the future on a 15-minute boundary, and stay within one NZ day. Times are stored in UTC and shown in NZ time.
- Cancelling an appointment requires a reason of up to 500 characters.
- Scheduling and rescheduling re-check the work order status, that its trade type and category are still active, and all availability rules. A PostgreSQL `btree_gist` exclusion constraint guarantees no overlapping appointments per technician. Rescheduling keeps the old appointment as cancelled.
- Removing a skill, changing working hours, adding time off, or deactivating is rejected (409) if it conflicts with the technician's scheduled appointments that have not ended. The response lists those appointments so they can be reassigned first. Scheduling and profile edits lock the technician row so they cannot interleave.

Audit:
- One `audit_events` table records target, action, actor and time, written in the same transaction as the change. Actions: technician account created, temporary password issued, password changed, skills changed, working hours changed, time off added or removed, technician details changed, deactivated, reactivated, and work order edited.
- Never store passwords or the free-text time-off reason in audit records. Time-off events record only the time range. Skill changes record the categories added and removed, working-hours changes record the hours before and after, and other edits record only which fields changed. Rejected changes are not audited.

Roles and screens:
- Business Owners and Administrators: request inbox and review, work orders, scheduling, technician management, and a simple weekly calendar (technicians as rows, days as columns). Drag-and-drop is deferred.
- Technicians: a read-only, phone-friendly My jobs screen for their own appointments only, showing customer name, phone, property address and job details. Starting and completing jobs, notes, photos, labour and materials were added in Scenario 3.
- Trade-licence tracking is deferred.

Decisions made while building (approved):
- Error codes: invalid input returns 400; an action not allowed in the record's current state returns 409 (reviewing twice, converting an unreviewed or converted request, editing a `Scheduled` work order, scheduling a work order that is already scheduled, an unavailable technician, an inactive category, a stale row version). An unknown or other technician's record returns 404.
- The API sends and receives all times in UTC (ISO 8601); the frontend shows them in NZ time. Working hours are NZ wall-clock times.
- Request and work order lists show the 200 most recent items, without paging.
- Review and conversion are recorded on the service request and in the work order status history rather than as audit events. Scheduling actions are recorded on the appointment (who booked or cancelled it, when, and why); rescheduling adds no status history entry because the status doesn't change. A reschedule reason is optional and defaults to "Rescheduled"; a cancellation reason is required.
- Technician email addresses cannot be changed after creation. Skills are set after the technician is created. A skill whose category is later deactivated may be kept.
- Wrong current passwords on change password don't count toward lockout; the endpoint is rate limited per IP instead.
- My jobs shows a technician's own scheduled appointments for a range of NZ days (default two weeks, at most 31). Technicians see the customer's name and phone, the property address and access notes, and the job details, but not the customer's email.
- Frontend navigation uses a small built-in hash router (`#/work-orders/{id}`) rather than a routing package.

### Scenario 3: Technician completes the job

Complete. Delivered in six approved steps: (1) domain and database; (2) start, needs another visit, complete, and the labour, materials and notes API with audit; (3) photos; (4) office additions (Work done, scheduling on-hold work orders, appointment outcomes, list columns and filters, calendar); (5) screens; (6) README and documentation. Tracked in GitHub issue #1; deferred items in #2–#6.

Work order statuses (only these transitions; anything else is rejected with 409):
- `Draft` → `Scheduled`: an Owner or Administrator schedules the first visit (Scenario 2 rules).
- `Scheduled` → `In progress`: the current-visit technician starts the job, at or after the appointment's start time. Starting earlier requires rescheduling.
- `Scheduled` or `In progress` → `On hold`: the current-visit technician marks "Needs another visit" with a reason of up to 500 characters, at or after the appointment's start time. From `Scheduled`, this handles no-access visits without starting the job.
- `On hold` → `Scheduled`: an Owner or Administrator schedules another visit, with any qualified technician, under the same availability and active-category checks.
- `In progress` → `Completed`: the current-visit technician completes the job with a summary of up to 4,000 characters. The work order must have at least one labour entry, from any visit.
- Cancelling an appointment returns the work order to its status before that visit was scheduled: `Draft` for a first visit, `On hold` for a later visit. "Cancel appointment and edit" is offered only on a first visit.
- Every transition is saved in the work order status history with who, when and the reason. The work order records who first started it and when, and who completed it and when.
- Completed work orders are read-only for everyone. Reopening and corrections are deferred (#6); this is the explicit rule for reopened jobs that the blueprint asks for.

Appointments:
- Statuses are `Scheduled`, `Cancelled` and `Completed`. Completing the job or marking "Needs another visit" completes the appointment and records its outcome (`JobCompleted`, or `NeedsAnotherVisit` with the reason), who and when. Starting the job leaves the appointment `Scheduled`.
- Only `Scheduled` appointments count for overlaps, so finishing early (including a no-access visit) frees the unused slot. Booked times still decide availability: a job running past its booked end does not block new bookings, and overlapping labour across different jobs is not blocked.
- Office staff cannot reschedule or cancel an in-progress job; the technician uses "Needs another visit" instead. Rescheduling and reassigning remain available for `Scheduled` work orders only.
- Profile-edit conflicts also include appointments whose work order is `In progress`, even after the booked end.

Access:
- The current-visit technician (on the work order's `Scheduled` appointment) can start the job, mark it as needing another visit, record work while it is `In progress`, and complete it. They can read every visit's records, but change or delete only their own.
- In My jobs, technicians can view their own completed visits, read-only: the visit's outcome and the records created up to that visit's completion, but not later records or the work order's later status.
- Other technicians get 404. A technician acting on an appointment that is no longer current (rescheduled, reassigned or cancelled) gets 409. Office staff can read everything on the work order page, edit only `Draft` work orders, and can only schedule another visit for `On hold` work orders. Office roles get 403 on the technician's endpoints.

Work records accumulate across visits. They can be added only while the work order is `In progress`, and each records who added it, when and during which appointment:
- Labour: start and end (entered in NZ time, stored in UTC) and an optional note. The end must be after the start, not in the future, and at most 12 hours later. Technicians can change or delete their own entries.
- Materials: description, quantity (greater than 0, up to 2 decimal places) and unit. Quantities only; prices and costs belong to Scenario 4. Technicians can change or delete their own entries.
- Notes: up to 2,000 characters, append-only. A correction is added as a new note; notes can't be edited or deleted.
- Photos: JPEG, PNG or HEIC up to 10 MB, with content checked like request photos, up to 20 per work order, and an optional caption of up to 200 characters. There are no photo type labels; the caption can say "Before" or "After". Technicians can change the caption of, or delete, their own photos. Files go to file storage; metadata goes in PostgreSQL.
- When completing, or marking "Needs another visit" from `In progress`, the form suggests a labour entry from this visit's start to now if the visit has none. The technician confirms or adjusts it; time is never recorded silently.

Audit:
- Add audit actions for labour entries changed and deleted, material usages changed and deleted, and job attachments changed (caption) and deleted. Changes record which fields changed, with the old and new times or quantities. Additions are not audited, and notes cannot change. Never copy note text, captions or photo contents into audit records.
- Nothing is deleted after completion, so later service history (Scenario 5) keeps every note and photo.

Database:
- `WorkOrders` gains started and completed fields and the completion summary, and the statuses `InProgress`, `OnHold` and `Completed`. `Appointments` gains the `Completed` status, completed fields, `Outcome` and `OutcomeReason`.
- New tables use the blueprint's names: `LabourEntries`, `MaterialUsages`, `JobNotes` and `JobAttachments`. One migration: `AddJobCompletion`.
- Technician actions lock the work order row. Office scheduling locks the work order, then the technician (the Scenario 2 order).

Screens:
- Technicians (phone first): after the appointment's start time, Start job and Needs another visit; while in progress, a work panel to add labour, materials, notes and photos (using the phone camera), and Complete job; read-only completed visits; the status or outcome of each job in My jobs.
- Business Owners and Administrators: a Work done section on the work order page (labour with total hours, materials, notes, photos, the summary and appointment outcomes); Schedule another visit for `On hold` work orders; Technician and Appointment columns and the new status filters on the Work orders list; completed appointments shown in a completed style on the calendar. On-hold jobs appear in the Work orders list.

Decisions made while building (approved):
- Every technician action (start, needs another visit, complete, and adding, changing or deleting a record) returns the updated job, so the screen shows the result without reloading.
- Office staff download job photos from the work order (`GET /api/work-orders/{id}/photos/{photoId}`); technicians from their appointment (`GET /api/me/appointments/{id}/photos/{photoId}`).
- Up to 10 photos per upload. One optional caption applies to every photo in that upload; each caption can be changed afterwards.
- Work records are listed oldest first (labour by start time), with the ID as a tie-breaker so photos from one upload keep a stable order.
- The suggested labour entry runs from the appointment's booked start, not the moment Start job was tapped, to now (at most 12 hours). It is offered only when this visit has no labour yet.
- JPEG and PNG photos show as thumbnails. HEIC photos show as a download link, because most browsers can't display them.
- Known cosmetic issue: on medium-width desktop windows the office header's Sign out button wraps onto a second line (Scenario 2 header styling).

Deferred (GitHub issues): offline use (#2), customer signatures (#3), materials catalogue (#4), invoicing (#5), and reopening or correcting completed jobs (#6).

### Scenario 4: Owner checks job profitability

Design approved; not yet built. Deliver in five steps, with approval after each: (1) domain and database; (2) costing API (cost rates, customer charge, unit costs, cost lines) with permissions and audit; (3) profitability calculation and report API; (4) screens; (5) README and documentation. Tracked in GitHub issue #7; deferred items in #4, #5 and #8–#11.

Goal: the system calculates revenue, costs and gross profit for completed jobs, from job records plus the money figures the office enters. Gross profit = customer charge − (labour + materials + travel and other costs). Gross margin = gross profit ÷ customer charge.

Money rules:
- All amounts are New Zealand dollars excluding GST, stored as exact decimals (`numeric(12,2)`). GST belongs to invoicing (#5).
- Customer charges, unit costs and cost-line amounts are $0.00 to $999,999.99. Hourly cost rates are $0.00 to $500.00.
- Calculations keep full precision and round to the cent only at the end. Margin is shown as "—" when the customer charge is $0.
- Profit is calculated when read, never stored, so corrections show immediately.

Costing inputs (only on `Completed` work orders; otherwise 409):
- Customer charge: one amount per work order, entered by the office. It stands in for invoicing until #5.
- Labour cost: each labour entry's hours × the technician's hourly cost rate (what the business pays, not what it charges) effective on the entry's NZ start date. Rates are effective-dated: adding a rate from a date never changes costs on entries before that date. A technician can't have two rates with the same effective date. A mistaken rate can be removed.
- Material cost: the office enters a unit cost for each material usage line; line cost = quantity × unit cost.
- Travel and other costs: `JobCosts` lines with a type (`Travel` or `Other`), a description of up to 200 characters and an amount. The office can add, change and delete them.
- Costing is a separate financial record: the Scenario 3 work records (labour, materials, notes, photos, summary) stay read-only after completion. Costing stays editable; locking it belongs with invoicing (#5).

Costing completeness:
- A job's costing is incomplete until it has a customer charge, a unit cost on every material line, and an effective rate for every technician on every date they logged labour. The response lists what is missing.
- Incomplete jobs appear in the profitability list, marked "Costing incomplete", and are left out of the totals.

Flags ("jobs with unexpected cost increases"):
- Labour over estimate: total labour time is more than 150% of the work order's estimated duration.
- Low margin: gross margin below 20% (costed jobs only).
- Both thresholds are fixed in code for now; making them configurable is deferred.

Access:
- Business Owners: everything, including technician cost rates, labour cost, totals, gross profit, margin and the Profitability page.
- Administrators: enter and change the customer charge, material unit costs and cost lines. The API never sends them cost rates, labour cost, totals, gross profit or margin; the rate and profitability endpoints return 403.
- Technicians: no access to any costing data (403). My jobs never shows prices.

Profitability report (Business Owners):
- Completed work orders in a range of NZ days by completion date (default: the current NZ month; at most 366 days), optionally filtered by trade type.
- Per job: reference, title, customer, completion date, customer charge, labour, materials, travel and other, gross profit, margin, flags and costing status.
- Summary: revenue, total costs, gross profit and margin over costed jobs, with the counts of costed and incomplete jobs.

Audit:
- Add audit actions for cost rates added and removed, customer charge set or changed, material unit cost set or changed, and cost lines added, changed and deleted, written in the same transaction. Record the old and new amounts (and the rate's effective date). Never copy cost-line descriptions into audit records. Unlike Scenario 3, additions are audited, because owners need to trace money.

Database:
- New tables: `TechnicianCostRates` (technician, hourly rate, effective-from NZ date, who set it and when; unique per technician and date) and `JobCosts` (work order, type, description, amount, who set it and when).
- `WorkOrders` gains the customer charge with who set it and when. `MaterialUsages` gains the unit cost with who set it and when.
- One migration: `AddJobCosting`. Costing edits lock the work order row; rate changes lock the technician row.

Screens:
- Technician page (Business Owners only): a Cost rate section with the current rate, the rate history and adding a rate from a date.
- Work order page, `Completed` only: a Costing section below Work done. The office enters the customer charge, a unit cost on each material line, and travel and other cost lines. Business Owners also see labour hours × rate per technician, the totals, gross profit, margin, flags and what is missing.
- Profitability (new menu item, Business Owners only): summary cards (revenue, total costs, gross profit, margin, costed and incomplete counts) above the job list, with the date range and trade filter. This page is the scenario's dashboard; the full Screen 1 dashboard is deferred.

Not in Scenario 4: invoicing and GST (#5), catalogue prices (#4), overheads, payroll on-costs, mileage tracking, costing for jobs that aren't completed, the full dashboard (#8), reports and revenue charts (#9), configurable flag thresholds (#10) and quotes (#11).

## 8. Database Principles

Use PostgreSQL with Entity Framework Core.

The initial database entities are:

- Customer
- Property
- TradeType
- ServiceCategory
- ServiceRequest
- ServiceRequestAttachment

Scenario 2 added:

- WorkOrder and WorkOrderStatusChange (status history)
- Technician, TechnicianSkill, TechnicianWorkingHours and TechnicianTimeOff
- Appointment (a `btree_gist` exclusion constraint prevents overlapping scheduled appointments per technician)
- AuditEvent

Scenario 3 added:

- LabourEntry, MaterialUsage, JobNote and JobAttachment (tables `LabourEntries`, `MaterialUsages`, `JobNotes` and `JobAttachments`)
- Started, completed and summary fields on WorkOrder, and completed and outcome fields on Appointment

Use UUID primary keys for business entities unless there is a clear technical reason otherwise.

Use appropriate foreign keys, unique constraints, indexes and validation rules.

Store uploaded file metadata in PostgreSQL, not the actual image files.

Use a safe and reliable approach for generating unique service request and work order numbers (each has its own PostgreSQL sequence). Never generate sequential numbers using COUNT(*) + 1.

## 9. Coding Standards

- Write clean, readable and maintainable code.
- Follow SOLID principles where appropriate.
- Use asynchronous programming for database and I/O operations.
- Use dependency injection.
- Apply DTOs for API request and response models.
- Validate incoming data on the backend.
- Handle exceptions consistently.
- Avoid unnecessary abstractions and overengineering.
- Use meaningful class, method and variable names.
- Do not duplicate business logic.
- Never store passwords or secrets in source code.

## 10. Testing Requirements

Use xUnit for backend unit and integration tests.

Write tests for:
- Business rules
- Input validation
- Database operations
- API endpoints
- Error handling
- Important edge cases

Do not consider a feature complete just because the code compiles.

## 11. How Claude Code Should Work

Follow these rules throughout development:

1. Understand the existing project structure before making changes.
2. Work on one clearly defined task at a time.
3. Explain the proposed approach before making significant changes.
4. Do not create unnecessary files or packages.
5. Do not modify unrelated code.
6. Ask before introducing major architectural or technology changes.
7. Explain important implementation decisions in plain English.
8. Run relevant tests after implementation.
9. Report files created or modified and any outstanding issues.
10. Do not claim a task is complete unless it has been verified.

## 12. Development Approach

Build the project incrementally.

For each feature:

1. Understand the business requirement.
2. Review the database design.
3. Implement the backend.
4. Add validation and tests.
5. Verify API behaviour.
6. Integrate the frontend.
7. Test the complete workflow.
8. Update documentation.

Do not generate the entire application in one prompt.

Prioritise correctness, maintainability, security and practical business value over unnecessary complexity.