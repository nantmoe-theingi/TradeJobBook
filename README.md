# TradeJobbook

A field service and technician management platform for small plumbing and electrical businesses in Auckland, New Zealand.

This repository contains the backend: an ASP.NET Core Web API (.NET 8) with PostgreSQL, organised into four projects:

| Project | Purpose |
|---|---|
| `TradeJobbook.Domain` | Business entities and rules |
| `TradeJobbook.Application` | Use cases (services) |
| `TradeJobbook.Infrastructure` | Database (EF Core + PostgreSQL) and file storage |
| `TradeJobbook.Api` | HTTP API and Swagger |

## Prerequisites

Install these first:

- **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)** — check with `dotnet --version` (should start with `8.`).
- **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** — make sure it is running (the whale icon appears in your menu bar or taskbar).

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

## Quick reference

| Task | Command |
|---|---|
| Start PostgreSQL | `docker compose up -d` |
| Apply migrations | `dotnet ef database update --project TradeJobbook.Infrastructure --startup-project TradeJobbook.Api` |
| Start the API | `dotnet run --project TradeJobbook.Api --launch-profile http` |
| Open Swagger | http://localhost:5287/swagger |
| Stop the API | Ctrl+C |
| Stop PostgreSQL (keeps data) | `docker compose stop` |
