# TradeJobbook

[![CI](https://github.com/nantmoe-theingi/TradeJobBook/actions/workflows/ci.yml/badge.svg)](https://github.com/nantmoe-theingi/TradeJobBook/actions/workflows/ci.yml)

A field service and technician management platform for small plumbing and electrical businesses in Auckland, New Zealand.

This repository contains an ASP.NET Core Web API (.NET 8) with PostgreSQL, organised into four projects, and a React + TypeScript frontend:

| Project | Purpose |
|---|---|
| `TradeJobbook.Domain` | Business entities and rules |
| `TradeJobbook.Application` | Use cases (services) |
| `TradeJobbook.Infrastructure` | Database (EF Core + PostgreSQL) and file storage |
| `TradeJobbook.Api` | HTTP API and Swagger |
| `TradeJobbook.Web` | React + TypeScript frontend for administrators (Vite) |

## Prerequisites

Install these first:

- **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)** — check with `dotnet --version` (should start with `8.`).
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

Install the Entity Framework Core command-line tool (only needed once per computer):

```bash
dotnet tool install --global dotnet-ef --version 8.0.11
```

If it is already installed, it may say it was reinstalled — that is fine. It may also print a longer message saying the tools directory is not on your `PATH`; `dotnet ef` normally still works. If the next command fails with `command not found` or `Could not execute because the specified command or file was not found`, follow the instructions in that `PATH` message, then open a new terminal and try again.

Then apply the migrations:

```bash
dotnet ef database update --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api
```

This creates the tables, the service request number sequence, and the starting data (the Plumbing and Electrical trade types and their service categories). It ends with `Done.`

Run this command again whenever new migrations are added to the project.

## 5. Start the API

```bash
dotnet run --project TradeJobbook.Api --launch-profile http
```

When you see `Now listening on: http://localhost:5287`, open Swagger in your browser:

**http://localhost:5287/swagger**

Swagger lists every endpoint and lets you try them out. A good first check is `GET /api/trade-types`, which should return Plumbing and Electrical.

> A log line saying `Failed to determine the https port for redirect` is expected with the `http` profile and can be ignored.

Uploaded photos are saved in a `local-storage/` folder in the repository root, which is ignored by Git.

To stop the API, press **Ctrl+C** in the terminal where it is running.

## 6. Stop PostgreSQL

```bash
docker compose stop
```

This stops the container but **keeps your data**. Start it again with `docker compose up -d`.

> **Warning:** `docker compose down -v` deletes the database volume and **all data in it**. Only use it if you deliberately want to start again with an empty database (you would then need to repeat step 4).

## Running the frontend

The frontend in `TradeJobbook.Web` is the administrator's **New service request** screen (Scenario 1): find or register a customer, choose or add a property, enter the job details, attach photos, review, and submit to get a reference number.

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

When Terminal 2 shows `Local: http://localhost:5173/`, open **http://localhost:5173** in your browser.

The browser only talks to the frontend at `localhost:5173`. Any request to `/api/...` is forwarded to the API at `localhost:5287` by Vite's development proxy (configured in `TradeJobbook.Web/vite.config.ts`), so no CORS setup is needed. If the API is not running, the screens show *"Could not reach the TradeJobbook API…"*.

> Submitting a request from the frontend saves real data to your development database, and photos to the `local-storage/` folder.

To stop, press **Ctrl+C** in each terminal.

**Frontend checks** (run from `TradeJobbook.Web`):

| Task | Command |
|---|---|
| Run the frontend tests (Vitest) | `npm test` |
| Check code style (oxlint) | `npm run lint` |
| Type-check and build for production | `npm run build` |

> **Adding or upgrading frontend packages:** npm 10.9.x has a bug that crashes when resolving Vitest's optional dependencies (`Cannot read properties of null (reading 'edgesOut')`). Use npm 11 for these changes, without installing it globally: `npx npm@11 install <package>`. Everyday commands (`npm ci`, `npm run dev`, `npm test`) work with npm 10.

## Running the tests

There are two xUnit test projects:

| Project | What it tests | Needs |
|---|---|---|
| `TradeJobbook.UnitTests` | Business rules (Domain) and use cases (Application) | Nothing — no database or Docker |
| `TradeJobbook.IntegrationTests` | Database access, migrations and seed data, file storage, and the API endpoints | **Docker Desktop running** |

The integration tests start their own temporary PostgreSQL container (using [Testcontainers](https://dotnet.testcontainers.org/)) and remove it when they finish. They never use your development database from step 2, and they do not need the `.env` file or the user secrets from step 3.

Run all tests (Docker Desktop must be running):

```bash
dotnet test
```

A successful run ends with one line per project, like:

```
Passed!  - Failed:     0, Passed:   101, Skipped:     0, Total:   101, ... - TradeJobbook.UnitTests.dll (net8.0)
Passed!  - Failed:     0, Passed:    54, Skipped:     0, Total:    54, ... - TradeJobbook.IntegrationTests.dll (net8.0)
```

The integration tests take about 20–30 seconds. The very first run takes longer while Docker downloads the images it needs.

To run only the unit tests (no Docker needed):

```bash
dotnet test TradeJobbook.UnitTests
```

If any test fails, the output names the test and shows what was expected and what actually happened. If the integration tests fail straight away with a Docker error, check that Docker Desktop is running.

### Frontend tests

The frontend has its own Vitest tests for its logic (API error handling, New Zealand dates, photo checks, and building the service request). `dotnet test` does not run them; run them from the frontend folder — no API, database, or Docker needed:

```bash
cd TradeJobbook.Web
npm test
```

A successful run ends with a summary like `Test Files  5 passed (5)` and `Tests  45 passed (45)`.

### Continuous integration

GitHub Actions runs two jobs at the same time on every push and pull request to `main` (see [`.github/workflows/ci.yml`](.github/workflows/ci.yml)):

- **build-and-test** — builds the .NET solution and runs the unit and integration tests.
- **frontend** — installs the frontend's packages with `npm ci`, then runs lint, the type check and production build, and the Vitest tests.

The **CI** badge at the top of this README shows whether the latest run passed; click it to see the run details. No secrets are needed — the integration tests create their own temporary database on GitHub's runner too.

You can also run the tests from VS Code's **Testing** panel (the flask icon in the sidebar) if you have the C# Dev Kit extension installed.

## Quick reference

| Task | Command |
|---|---|
| Start PostgreSQL | `docker compose up -d` |
| Apply migrations | `dotnet ef database update --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api` |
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
