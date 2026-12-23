# Booking Platform

A hotel booking system with dynamic pricing. Portfolio project built with C# / ASP.NET Core.

## Features

- Catalog: hotels, room types and rooms (managed by an admin, readable publicly)
- JWT authentication with `Admin` and `RegularUser` roles
- Bookings reference a room **type**; a specific room is assigned at check-in
- Availability is calculated per night; the price is the sum of nightly prices (a date-specific price override or the base price)
- Overbooking protection with optimistic concurrency
- Owners and managers run their own hotels in a web extranet; an admin reviews new ones
- Hotel photos, reviewed one by one before guests see them
- Guests book, pay and cancel; a signed payment webhook confirms the booking and cancellations are refunded
  (the payment provider is a fake, no money moves)

## Tech stack

- ASP.NET Core Web API (.NET 10), EF Core
- Web: Next.js 16, TypeScript, Tailwind CSS v4
- Database: PostgreSQL 17 (Npgsql), started with Docker Compose — see [docs/DATABASE.md](docs/DATABASE.md)
- JWT + BCrypt, OpenAPI + Swagger UI

## Repository structure

```
backend/                 backend: BookingPlatform.sln, src/booking — Web API
frontend/                web application (Next.js), see frontend/README.md
infrastructure/          Docker and database scripts
docs/                    PRD, architecture, database, API, business rules, security, testing, roadmap
docker-compose.yml       local infrastructure
```

## Running the backend

```bash
cp .env.example .env            # then set POSTGRES_PASSWORD
docker compose up -d db mailpit storage

cd backend/src/booking
dotnet user-secrets set "Jwt:Key" "<long-random-key>"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=booking;Username=booking;Password=<POSTGRES_PASSWORD>"
dotnet ef database update
dotnet run
```

Use the port from `POSTGRES_PORT` if you changed it. The connection string can also be set with the
`ConnectionStrings__DefaultConnection` environment variable; both the API and `dotnet ef` read it.
The API refuses to start without it.

Swagger UI is available at the URL from `Properties/launchSettings.json`.

Hotel photos are kept in S3-compatible storage: the `storage` container in development. Outside development set
`Storage__ServiceUrl`, `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Bucket` and, if the provider needs it,
`Storage__Region`; create the bucket yourself and keep it private.

In development, emails go to [Mailpit](https://mailpit.axllent.org/): read them at http://localhost:8025.
Nothing is sent anywhere else. Outside development, set `Email__Host`, `Email__Port`, `Email__UserName`,
`Email__Password`, `Email__FromAddress` and `Email__WebBaseUrl` for any SMTP provider. The connection uses
STARTTLS unless `Email__Security` says `SslOnConnect`.

## Running the web application

See [frontend/README.md](frontend/README.md).

## Tests

```bash
dotnet test backend/BookingPlatform.sln
```

The integration tests start PostgreSQL in Docker, so Docker must be running.

## Running in Docker

The backend and the web application are separate stacks that start, stop and rebuild independently. They meet
on the shared network `booking-net`.

```bash
# Backend: PostgreSQL, Mailpit, photo storage and the API (set JWT_KEY in .env first, 32+ random characters)
docker compose --profile api up -d --build        # API at http://localhost:5183, migrations applied at start

# Web application, from its own file
docker compose -f docker-compose.frontend.yml up -d --build   # http://localhost:3100
```

Either can run without the other. The web container reads the API address from `API_BASE_URL`
(default `http://api:8080`, the API container). To use an API started with `dotnet run`, set
`API_BASE_URL=http://host.docker.internal:5183`. The containers use the development configuration and are for
local use only; `Database__MigrateOnStartup` is an opt-in switch that applies migrations when the API starts.

## Local infrastructure

`docker compose up -d db mailpit storage` (see above) starts only PostgreSQL, the development mail catcher and the
photo storage. Data is kept in the `db-data` and `storage-data` volumes; caught emails are not kept.

## Documentation

See the [docs/](docs/) folder for details.
