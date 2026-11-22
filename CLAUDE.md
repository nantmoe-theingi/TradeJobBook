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
| 3 | Technician completes the job | Only the assigned technician records the work, materials, photos and labour time; the work order becomes `Completed` and its history is saved | Planned |
| 4 | Owner checks job profitability | The Business Owner can review revenue, costs and gross profit for completed jobs | Planned |
| 5 | Repeat service for equipment | Service history is kept against the customer's property and equipment, so later visits can see earlier work | Planned |

Converting a reviewed request into a work order is part of the work order module, delivered with Scenario 2.

Authentication is a cross-cutting capability rather than a scenario: each person signs in with an individual account, and access depends on their role (see section 2). Sign-in, sessions, role-based access, first-owner setup, Technician accounts created by Business Owners and Administrators (with server-generated temporary passwords that must be changed at first sign-in), and changing your own password are in place. Creating Administrator accounts, role changes, email password reset, and multi-factor authentication (MFA) are future work.

Accountability is also cross-cutting: record who performed important actions and when, especially technician assignments, appointment changes, job status changes, and user or role changes. Scenario 2 records this in the `AuditEvents` table (technician accounts and profiles, password changes, work order edits), the work order status history, and who/when fields on service requests (review, conversion) and appointments (booking, cancellation). Later scenarios extend the same approach.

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
- Work order: `Draft` → `Scheduled`; cancelling the appointment returns it to `Draft`. Every status change is saved in the work order status history with who and when.
- Later work: declining or cancelling requests, cancelling work orders, and the blueprint's `Cancelled` and `On Hold` work order states.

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
- Technicians: a read-only, phone-friendly My jobs screen for their own appointments only, showing customer name, phone, property address and job details. Starting and completing jobs, notes, photos, labour and materials belong to Scenario 3.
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