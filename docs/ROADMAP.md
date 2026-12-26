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
- Validation limits as constants; `varchar(n)` columns; auth input validation (`201`/`409`, lower-cased emails, `UserDto`); pagination of list endpoints
- Upgrade to .NET 10 (EF Core 10, Npgsql 10, Microsoft.OpenApi 2; .NET 10 SDK required)
- Rate limiting and global exception handling
- ASP.NET Core Identity, 15-minute access tokens, rotating refresh tokens with reuse detection, account lockout
- Per-night inventory with a database constraint, expiring holds, check-in with room assignment, check-out
- Partners: hotel owners and managers, moderation of new hotels, prices by date
- Payments with a fake provider: signed webhooks, confirmation by payment, full refunds
- Web application for travelers: search, property page, booking, test payment, cancellation, Ukrainian and English
- Partner extranet (properties, room types, rooms, prices by date, bookings, team) and admin moderation
- Team invitations the person accepts; client addresses from trusted proxies for rate limits
- Email confirmation; an email queue sent over SMTP; invitations by email
- Hotel photos: S3-compatible storage, re-encoded uploads, per-photo moderation
- Saved properties (favorites)
- Guest reviews after check-out, with an average on the property page and admin hiding
- Audit trail of changes, per-hotel and admin views; limits on room types and rooms; webhook rate limit; re-review on description edits
- Password reset by email link and password change; sessions end on both
- Docker: separate images and compose files for the backend and the web application
- Hotel time zones: "today" is the date at the hotel
- Ratings in search results, with sorting by rating

## Next

