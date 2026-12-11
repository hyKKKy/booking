# Booking Platform

A hotel booking system with dynamic pricing. Portfolio project built with C# / ASP.NET Core.

## Features

- Catalog: hotels, room types and rooms (managed by an admin, readable publicly)
- JWT authentication with `Admin` and `RegularUser` roles
- Bookings reference a room **type**; a specific room is assigned at check-in
- Availability is calculated per night; the price is the sum of nightly prices (a date-specific price override or the base price)
- Overbooking protection with optimistic concurrency
- Guests create, list and cancel their bookings; an admin confirms them

## Tech stack

- ASP.NET Core Web API (.NET 9), EF Core
- Database: SQL Server (LocalDB) for now; migration to PostgreSQL is planned — see [docs/ROADMAP.md](docs/ROADMAP.md)
- JWT + BCrypt, OpenAPI + Swagger UI

## Repository structure

```
backend/                 backend: BookingPlatform.sln, src/booking — Web API
frontend/                client application (planned)
infrastructure/          Docker and database scripts
docs/                    PRD, architecture, database, API, business rules, security, testing, roadmap
docker-compose.yml       local infrastructure
```

## Running the backend

```bash
cd backend/src/booking
dotnet user-secrets set "Jwt:Key" "<long-random-key>"
dotnet ef database update
dotnet run
```

Swagger UI is available at the URL from `Properties/launchSettings.json`.

## Tests

```bash
dotnet test backend/BookingPlatform.sln
```

## Local infrastructure

```bash
cp .env.example .env
docker compose up -d db
```

## Documentation

See the [docs/](docs/) folder for details.
