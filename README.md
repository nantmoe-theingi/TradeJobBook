# TradeJobbook

[![CI](https://github.com/nantmoe-theingi/TradeJobBook/actions/workflows/ci.yml/badge.svg)](https://github.com/nantmoe-theingi/TradeJobBook/actions/workflows/ci.yml)

A field service and technician management platform for small plumbing and electrical businesses in Auckland, New Zealand.

This repository contains an ASP.NET Core Web API (.NET 10 LTS) with PostgreSQL, organised into four projects, and a React + TypeScript frontend:

| Project | Purpose |
|---|---|
| `TradeJobbook.Domain` | Business entities and rules |
| `TradeJobbook.Application` | Use cases (services) |
| `TradeJobbook.Infrastructure` | Database (EF Core + PostgreSQL) and file storage |
| `TradeJobbook.Api` | HTTP API and Swagger |
| `TradeJobbook.Web` | React + TypeScript frontend for office staff and technicians (Vite) |

## Prerequisites

Install these first:

- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (10.0.404 or a later 10.0.4xx patch; the version is pinned in `global.json`) — check with `dotnet --version` in the repository folder (should show `10.0.4…`).
- **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** — make sure it is running (the whale icon appears in your menu bar or taskbar).
- **[Node.js 22](https://nodejs.org/)** (22.12 or later, which includes npm) — needed for the frontend. Check with `node --version` (should start with `v22.`).

All commands below are run from the repository root folder (the folder containing `TradeJobbook.sln`) unless stated otherwise.

## 1. Choose a local database password

Docker Compose reads the PostgreSQL password from a file named `.env` in the repository root. This file is ignored by Git, so your password is never committed.

Create it, replacing `your-local-password` with a password of your choice:

```bash
echo "POSTGRES_PASSWORD=your-local-password" > .env
```

> Use the same password again in step 3. If you start PostgreSQL without a `.env` file, Docker Compose stops with the message `Set POSTGRES_PASSWORD in .env`.

## 2. Start PostgreSQL

```bash
docker compose up -d
```

This starts PostgreSQL 16 in a container named `tradejobbook-postgres`, with:

| Setting | Value |
|---|---|
| Host | `localhost` |
| Port | `5433` (not the usual 5432, to avoid clashing with any other PostgreSQL on your computer) |
| Database | `tradejobbook` |
| Username | `tradejobbook` |
| Password | the one you put in `.env` |

Check that it is running:

```bash
docker compose ps
```

The `STATUS` column should say `Up`.

> **Changing the password later:** PostgreSQL only uses the `.env` password the first time the database is created. Editing `.env` afterwards does not change the existing database's password.

## 3. Give the API its connection string

The API reads its database connection string from .NET **user secrets**, which are stored in your user profile — outside the project folder — so they are never committed.

Run this once, replacing `your-local-password` with the password from step 1:

```bash
cd TradeJobbook.Api
dotnet user-secrets set "ConnectionStrings:TradeJobbook" "Host=localhost;Port=5433;Database=tradejobbook;Username=tradejobbook;Password=your-local-password"
cd ..
```

Check it was saved (this prints the value, including your password, to your terminal only):

```bash
dotnet user-secrets list --project TradeJobbook.Api
```

> If the API later stops with `Connection string 'ConnectionStrings:TradeJobbook' is not configured`, this step has not been done.

## 4. Create the database tables (EF Core migrations)

Install the Entity Framework Core command-line tool. Its version is pinned in `dotnet-tools.json` in the repository root, so this installs it for this project only (nothing is installed globally). Run it once after cloning, and again if `dotnet-tools.json` changes:

```bash
dotnet tool restore
```

It should say `Tool 'dotnet-ef' (version '10.0.15') was restored.`

Then apply the migrations:

```bash
dotnet ef database update --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api
```

This creates the tables, the service request and work order number sequences, the starting data (the Plumbing and Electrical trade types and their service categories), the tables for user accounts with the three roles (Business Owner, Administrator, and Technician), the tables for work orders, technicians, appointments, and audit records, and the tables for the work technicians record on a job (labour, materials, notes, and photos). It ends with `Done.`

Run this command again whenever new migrations are added to the project. It only applies migrations your database doesn't have yet, and keeps your existing data. To see which migrations are applied, run `dotnet ef migrations list --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api` (any not yet applied are marked `(Pending)`).

## 5. Create the first Business Owner account

Nobody can sign in until the first account exists. Create the Business Owner with the one-off `create-owner` command, replacing the email address and name with your own:

```bash
dotnet run --project TradeJobbook.Api -- create-owner --email owner@example.co.nz --name "Your Name"
```

It asks for the password twice, at a hidden prompt (nothing appears as you type). The password must be at least 12 characters, with an uppercase letter, a lowercase letter, and a digit. It is never stored in settings, shown on screen, or logged. When it succeeds you'll see:

```
Business Owner owner@example.co.nz created. You can now sign in.
```

What the command does and doesn't do:

- It only works when **no users exist at all**. Afterwards it refuses (`Users already exist; create-owner only runs on an empty user store. Nothing was changed.`), so it can't add a second owner or replace a password.
- It checks the database is reachable and **every migration from step 4 is applied**; if not, it tells you which command to run and changes nothing.
- It exits without starting the web server. Exit codes: `0` created, `1` refused or failed (nothing was changed), `2` missing or wrong arguments (shows the usage).

> Until the owner exists, the API logs a warning at startup: `No users exist. Nobody can sign in until you run: …`.
>
> Technicians are added from within the app, on the **Technicians** screen (see [Using TradeJobbook](#using-tradejobbook)). Adding more Business Owners or Administrators is a later feature.

## 6. Start the API

```bash
dotnet run --project TradeJobbook.Api --launch-profile http
```

When you see `Now listening on: http://localhost:5287`, open Swagger in your browser:

**http://localhost:5287/swagger**

Swagger lists every endpoint and lets you try them out. Every endpoint except signing in needs a signed-in user, so requests return `401` until you sign in:

1. Open **`POST /api/auth/login`**, click **Try it out**, enter the email and password from step 5, and click **Execute**. It should return `200` with your name and role.
2. Swagger now sends your session cookie with every request, and (in Development only) adds the antiforgery token to `POST` requests for you.
3. A good first check is `GET /api/trade-types`, which should return Plumbing and Electrical.

> A log line saying `Failed to determine the https port for redirect` is expected with the `http` profile and can be ignored.

Uploaded photos (on service requests and on jobs) are saved in a `local-storage/` folder in the repository root, which is ignored by Git.

To stop the API, press **Ctrl+C** in the terminal where it is running.

## 7. Stop PostgreSQL

```bash
docker compose stop
```

This stops the container but **keeps your data**. Start it again with `docker compose up -d`.

> **Warning:** `docker compose down -v` deletes the database volume and **all data in it**. Only use it if you deliberately want to start again with an empty database (you would then need to repeat steps 4 and 5).

## Running the frontend

The frontend in `TradeJobbook.Web` has the office screens for Business Owners and Administrators (recording and reviewing service requests, work orders, scheduling, technicians, and the weekly calendar) and the **My jobs** screens where technicians start, record, and complete their jobs. See [Using TradeJobbook](#using-tradejobbook) for what each screen does.

**First time only** — install the frontend's packages:

```bash
cd TradeJobbook.Web
npm ci
cd ..
```

`npm ci` installs exactly the versions recorded in `package-lock.json`. Run it again whenever `package-lock.json` changes (for example after pulling new commits).

**Start everything** — make sure PostgreSQL is running (step 2), then use **two terminals**:

```bash
# Terminal 1 — the API (from the repository root)
dotnet run --project TradeJobbook.Api --launch-profile http
```

```bash
# Terminal 2 — the frontend
cd TradeJobbook.Web
npm run dev
```

When Terminal 2 shows `Local: http://localhost:5173/`, open **http://localhost:5173** in your browser and **sign in** with the Business Owner account from step 5. The header shows the menu for your role, who is signed in, **Change password**, and **Sign out**.

- If you're inactive for 30 minutes, or 8 hours after signing in, the session ends and the sign-in page appears with *"Your session has ended…"*. Anything you had entered in the New service request form is kept if you sign in again as the same person, and while you visit other pages.
- Pages have their own addresses (for example `http://localhost:5173/#/work-orders`), so the browser's Back button, bookmarks, and opening links in a new tab all work.

The browser only talks to the frontend at `localhost:5173`. Any request to `/api/...` is forwarded to the API at `localhost:5287` by Vite's development proxy (configured in `TradeJobbook.Web/vite.config.ts`), so the browser sees one website: it sends the session cookie automatically and no CORS setup is needed. If the API is not running, the screens show *"Could not reach the TradeJobbook API…"*.

> Everything you do in the frontend saves real data to your development database, and photos to the `local-storage/` folder.

To stop, press **Ctrl+C** in each terminal.

**Frontend checks** (run from `TradeJobbook.Web`):

| Task | Command |
|---|---|
| Run the frontend tests (Vitest) | `npm test` |
| Check code style (oxlint) | `npm run lint` |
| Type-check and build for production | `npm run build` |

> **Adding or upgrading frontend packages:** npm 10.9.x has a bug that crashes when resolving Vitest's optional dependencies (`Cannot read properties of null (reading 'edgesOut')`). Use npm 11 for these changes, without installing it globally: `npx npm@11 install <package>`. Everyday commands (`npm ci`, `npm run dev`, `npm test`) work with npm 10.

## Using TradeJobbook

**Business Owners and Administrators** use the menu across the top: **New request · Requests · Work orders · Schedule · Technicians**.

1. **New request** — record a job received by phone or email: customer, property, trade and category, title and description, priority, preferred date, and photos. It is saved as `New` with a reference such as `SR-000001`.
2. **Requests** — the inbox, newest first, filtered by status. Open a request to see its details and photos, then **Mark as reviewed** (with an optional note).
3. **Convert to work order** — on a reviewed request. Correct the trade, category, priority, title, or description if needed and set the estimated duration (60 minutes by default). This creates a `Draft` work order such as `WO-000001`. Corrections are saved on the work order only: the original request is never changed.
4. **Technicians** — **Add technician** creates their sign-in account with Monday–Friday 8:00 am – 5:00 pm working hours and shows a **temporary password once**. Give it to the technician; they must choose their own password when they first sign in. On their profile, set their **skills** (the service categories they're qualified for), working hours, and time off. **Issue new temporary password** helps a technician who forgot their password or is locked out. **Deactivate** stops them signing in and being booked.
5. **Work orders** — the list shows each work order's technician and appointment, filtered by status. Open a `Draft` work order to edit it or **Schedule** it: choose a date, start time, and duration, **Check availability**, and book an available technician. The work order becomes `Scheduled`. A scheduled work order can be rescheduled or reassigned, or its appointment cancelled (with a reason), which returns it to `Draft` so it can be edited and scheduled again. Once the technician has started the job it can't be rescheduled or cancelled from the office; the technician marks **Needs another visit** instead, and the work order becomes `On hold` with their reason. Open an `On hold` work order and click **Schedule another visit** (any qualified technician). The **Visits** section lists each finished visit and its outcome, and **Work done** shows who started and completed the job, the completion summary, labour with total hours, materials, notes, and photos.
6. **Schedule** — the weekly calendar: technicians as rows, Monday to Sunday as columns, showing working hours, time off, and appointments. In-progress, completed, and needs-another-visit appointments each have their own style. Click an appointment to open its work order.

**Technicians** see **My jobs**: their own visits for the next two weeks, grouped by day, with each job's status or outcome. It's designed for a phone. Opening a job shows the time, address and access notes, the customer's name with a button to call them, and what the job is. Then:

1. **Start job** appears at the appointment's start time (not before). The work order becomes `In progress`.
2. While it's in progress, record the work: **labour** (start and end time, optional note), **materials** (description, quantity, and unit), **notes**, and **photos** (taken with the phone's camera or chosen from the gallery, up to 10 at a time and 20 per job, each with an optional caption such as "Before" or "After"). Technicians can change or delete their own labour, materials, and photos. Notes can't be changed; add a new note to correct one.
3. **Complete job** asks for a summary of what was done and needs at least one labour entry. If this visit has no labour yet, it suggests an entry from the appointment's start to now, which the technician can add or adjust. The work order becomes `Completed`.
4. **Needs another visit** (for example no access, or a part on order) asks for a reason and ends the visit. It can be used once the appointment has started, whether or not the job was started. The work order becomes `On hold` until the office books another visit, possibly with another technician, who sees everything recorded so far.

A finished visit stays in My jobs, read-only, with its outcome. **Completed work orders are read-only for everyone**; reopening or correcting them is planned for later.

**Work order statuses**

| Status | Meaning | Next |
|---|---|---|
| `Draft` | Not booked yet; can be edited | Scheduled (office books a visit) |
| `Scheduled` | A visit is booked | In progress (technician starts) or On hold (needs another visit); cancelling returns to Draft for a first visit, On hold for a later one |
| `In progress` | The technician is working on it | Completed or On hold |
| `On hold` | Needs another visit | Scheduled (office books another visit) |
| `Completed` | Finished; read-only | — |

Every status change is kept in the work order's **History** with who and when.

**Scheduling rules.** A technician can be booked only if they are active, qualified for the work order's category, working for the whole appointment, not on time off, and not already booked then. Appointments are 15 minutes to 10 hours long, in 15-minute steps, start on a 15-minute boundary, and finish on the same day. Back-to-back appointments are allowed. If two people book the same technician at the same moment, only one booking succeeds. A technician's skills, working hours, time off, or active status can't be changed in a way that breaks their booked appointments; the screen lists those appointments so they can be reassigned first.

All times are shown in New Zealand time, including across daylight saving changes.

**Audit trail.** Adding a technician, issuing temporary passwords, password changes, changes to technicians' details, skills, working hours, time off, and active status, work order edits, and changes or deletions of labour, materials, and photo captions are recorded with who did it and when. Passwords, the free-text time-off reason, note text, captions, and photos are never copied into the audit trail. There is no screen for the audit trail yet.

**Known issue.** On a medium-width desktop window, the **Sign out** button in the office menu wraps onto a second line. Everything still works; widen the window or zoom out slightly if it bothers you.

## Signing in and security

TradeJobbook uses **ASP.NET Core Identity with a secure session cookie** for the browser app. The cookie is `HttpOnly` (JavaScript can't read it), `SameSite=Strict`, and `Secure` outside Development; no sign-in token is stored by the frontend.

**Who can do what**

| Endpoint | Signed out | Technician | Business Owner / Administrator |
|---|---|---|---|
| `POST /api/auth/login`, `GET /api/auth/antiforgery` | ✅ | ✅ | ✅ |
| `GET /api/auth/me`, `POST /api/auth/logout` | `401` | ✅ | ✅ |
| `POST /api/auth/change-password` | `401` | ✅ | ✅ |
| `GET /api/trade-types` and its service categories | `401` | ✅ | ✅ |
| Customers, properties, service requests (record, review, convert), work orders, scheduling, `/api/schedule/week`, and `/api/technicians` | `401` | `403` | ✅ |
| `/api/me/appointments` (My jobs: the technician's own appointments only, including starting and completing jobs and recording labour, materials, notes, and photos) | `401` | ✅ | `403` |

Every other endpoint, including any added later, requires a signed-in user unless it is explicitly marked as public.

**Sessions**

- A session ends after **30 minutes without activity** (each request extends it) and **8 hours after signing in** at the latest, however active you are.
- Closing the browser ends the session.
- If an account's password changes, a technician is deactivated, or a new temporary password is issued, the account's other sessions end within 5 minutes. Changing your own password keeps your current session (its 8-hour limit still counts from when you signed in).

**Temporary passwords**

- Generated by the server (16 characters) and shown **only once**, to the person who added the technician or issued the password. They are never logged, cached, or stored except as a password hash.
- After signing in with a temporary password, the only things the account can do are change it, sign out, and see who is signed in; everything else returns `403` until the password is changed.
- Change password allows 10 attempts per 10 minutes from each IP address.

**Protection against forged requests (CSRF)**

Every `POST`, `PUT`, `PATCH`, and `DELETE` must include an antiforgery token in the `X-XSRF-TOKEN` header, or it is rejected with `400` (*"The request could not be verified…"*). The frontend does this automatically. Any other client must first call `GET /api/auth/antiforgery`, then send the returned token in that header, and fetch a new token after signing in or out (tokens are tied to the signed-in user).

**Sign-in protection**

- **10 sign-in attempts per 10 minutes** from each IP address; after that the API answers `429` with a `Retry-After` header.
- **5 wrong passwords in a row lock the account for 15 minutes.**
- Every failed sign-in gets the same message (*"Invalid email or password, or too many attempts…"*), so it never reveals whether an account exists.

> **Before deploying:** serve the frontend and API from the same site over HTTPS (the session cookie is `Secure`, with the `__Host-` prefix, outside Development). If the API runs behind a reverse proxy or load balancer, configure ASP.NET Core's forwarded headers with the proxy's address, or every client will appear to share the proxy's IP address for the sign-in rate limit.

## Running the tests

There are two xUnit test projects:

| Project | What it tests | Needs |
|---|---|---|
| `TradeJobbook.UnitTests` | Business rules (Domain) and use cases (Application) | Nothing — no database or Docker |
| `TradeJobbook.IntegrationTests` | Database access, migrations and seed data, file storage, the API endpoints, sign-in and sessions, permissions, temporary passwords, scheduling and double-booking protection, starting and completing jobs (including job records, photos, and who may change them), and the `create-owner` command | **Docker Desktop running** |

The integration tests start their own temporary PostgreSQL container (using [Testcontainers](https://dotnet.testcontainers.org/)) and remove it when they finish. They never use your development database from step 2, and they do not need the `.env` file or the user secrets from step 3.

Run all tests (Docker Desktop must be running):

```bash
dotnet test
```

A successful run ends with one line per project, like:

```
Passed!  - Failed:     0, Passed:   290, Skipped:     0, Total:   290, ... - TradeJobbook.UnitTests.dll (net10.0)
Passed!  - Failed:     0, Passed:   345, Skipped:     0, Total:   345, ... - TradeJobbook.IntegrationTests.dll (net10.0)
```

The integration tests take about 4–8 minutes. The very first run takes longer while Docker downloads the images it needs.

To run only the unit tests (no Docker needed):

```bash
dotnet test TradeJobbook.UnitTests
```

If any test fails, the output names the test and shows what was expected and what actually happened. If the integration tests fail straight away with a Docker error, check that Docker Desktop is running.

### Frontend tests

The frontend has its own Vitest tests for its logic (API error handling, antiforgery tokens and sign-in, New Zealand dates and times including daylight saving, photo checks, building the service request, page addresses, which screens each role sees, the weekly calendar layout, the actions each work order status allows, conflict messages, technicians' skills and working hours, My jobs, and which job actions a technician has and the suggested labour entry). `dotnet test` does not run them; run them from the frontend folder — no API, database, or Docker needed:

```bash
cd TradeJobbook.Web
npm test
```

A successful run ends with a summary like `Test Files  15 passed (15)` and `Tests  151 passed (151)`.

### Continuous integration

GitHub Actions runs two jobs at the same time on every push and pull request to `main` (see [`.github/workflows/ci.yml`](.github/workflows/ci.yml)):

- **build-and-test** — builds the .NET solution, runs the unit and integration tests, and adds a **Backend test results** table (passed, failed, and skipped counts per test project, plus any failed tests) to the run's summary page.
- **frontend** — installs the frontend's packages with `npm ci`, then runs lint, the type check and production build, and the Vitest tests.

The **CI** badge at the top of this README shows whether the latest run passed; click it to see the run details. No secrets are needed — the integration tests create their own temporary database on GitHub's runner too.

You can also run the tests from VS Code's **Testing** panel (the flask icon in the sidebar) if you have the C# Dev Kit extension installed.

## Quick reference

| Task | Command |
|---|---|
| Start PostgreSQL | `docker compose up -d` |
| Install the EF Core tool (after cloning) | `dotnet tool restore` |
| Apply migrations | `dotnet ef database update --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api` |
| List migrations (shows any pending) | `dotnet ef migrations list --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api` |
| Create the first Business Owner (once) | `dotnet run --project TradeJobbook.Api -- create-owner --email <email> --name "<name>"` |
| Start the API | `dotnet run --project TradeJobbook.Api --launch-profile http` |
| Open Swagger | http://localhost:5287/swagger |
| Stop the API | Ctrl+C |
| Stop PostgreSQL (keeps data) | `docker compose stop` |
| Run all tests (Docker running) | `dotnet test` |
| Run only the unit tests | `dotnet test TradeJobbook.UnitTests` |
| Install frontend packages (first time) | `cd TradeJobbook.Web && npm ci` |
| Start the frontend | `cd TradeJobbook.Web && npm run dev` |
| Open the frontend | http://localhost:5173 |
| Run the frontend tests | `cd TradeJobbook.Web && npm test` |
