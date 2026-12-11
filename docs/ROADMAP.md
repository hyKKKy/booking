# Roadmap

> Placeholder. Updated as work progresses.

## Done

- Authentication (JWT, BCrypt, roles)
- Catalog: hotels, room types, rooms
- Global normalization of input strings
- Booking core: pricing, availability, creation with retry on conflict, my bookings, cancellation, admin confirmation
- Unit tests for the booking rules

## Migration to PostgreSQL

1. Replace the `Microsoft.EntityFrameworkCore.SqlServer` package with `Npgsql.EntityFrameworkCore.PostgreSQL`; `UseSqlServer` → `UseNpgsql`.
2. Concurrency token: `rowversion` (SQL Server) → the `xmin` system column (PostgreSQL) for `RoomType` and `Booking`.
3. Unique index violations: error numbers 2601/2627 → SQLSTATE `23505` (`PostgresException.SqlState`).
4. Delete the SQL Server migrations and create a new initial migration.
5. Read the connection string from environment variables; start the database with `docker compose up -d db`.

## Next

TODO
