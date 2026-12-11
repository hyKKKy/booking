# Roadmap

> Placeholder. Updated as work progresses.

## Done

- Authentication (JWT, BCrypt, roles)
- Catalog: hotels, room types, rooms
- Global normalization of input strings
- Booking core: pricing, availability, creation with retry on conflict, my bookings, cancellation, admin confirmation
- Unit tests for the booking rules
- Guest search: available room types for a city, dates and guests, with per-night prices
- API integration tests on PostgreSQL (Testcontainers): authorization matrix and parallel booking scenarios
- Migration from SQL Server to PostgreSQL 17 (Npgsql, `xmin`, SQLSTATE `23505`, new initial migration)

## Next

TODO
