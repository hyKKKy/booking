# Testing

```bash
dotnet test backend/BookingPlatform.sln
```

## Unit tests (`backend/tests/booking.UnitTests`)

xUnit v3, no database. They cover the rules in `Domain/` and on the `Booking` entity: nights of a
stay, stay validation (with `FakeTimeProvider`), nightly pricing, availability and status transitions.

## Planned

API integration tests against a real database, including the authorization matrix and parallel
booking of the last room. Until then `BookingService`, its queries, the retry on concurrency
conflicts and the endpoints have no automated tests.
