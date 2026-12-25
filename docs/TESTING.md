# Testing

```bash
dotnet test backend/BookingPlatform.sln
```

The integration tests need Docker (they start PostgreSQL 17 with Testcontainers). To run only the
unit tests: `dotnet test backend/tests/booking.UnitTests`.

## Unit tests (`backend/tests/booking.UnitTests`)

xUnit v3, no database. They cover the rules in `Domain/` and on the `Booking` entity: nights of a
stay, stay validation (with `FakeTimeProvider`), nightly pricing, availability and status transitions.

## Integration tests (`backend/tests/booking.IntegrationTests`)

The real API (`WebApplicationFactory<Program>`) on a real PostgreSQL, with the real migrations.

- **One container per run.** The container and the API host are an xUnit assembly fixture
  (`ApiFixture`). Respawn empties all tables before every test, so tests do not depend on each other
  or on their order. Tests run one after another; parallelism happens inside a test.
- **Controlled time.** The application's `TimeProvider` is a `FakeTimeProvider` that starts at
  2030-01-15 12:00 UTC in every test. Tests use dates relative to it (`Today`) and move it with
  `Fixture.Time.Advance(...)`.
- **Authentication.** Users are created in the database and get a token from the application's own
  `ITokenService`; there is no separate test login path.
- **Seeding** goes through `TestData`, directly into the database. Assertions on stored state use a
  separate database context.

| File | What it proves |
|---|---|
| `BookingFlowTests` | create, price snapshot, over-posted fields ignored, date rules, sold out, back-to-back stays, list, cancel, confirm |
| `BookingAuthorizationTests` | 401 / 403 / 404 / success for every booking endpoint and caller |
| `CatalogAuthorizationTests` | the same matrix for hotels, room types, rooms and `auth/me` |
| `SearchTests` | city, guests, availability per night, per-night prices, ordering, validation, anonymous access |
| `HotelTimeZoneTests` | "today" at the hotel for booking, search and prices; setting and keeping the zone |
| `RoomTypeChangeTests` | when a room may or may not move to another room type |
| `BookingConcurrencyTests` | parallel requests: last room, overlapping dates, more requests than rooms, confirm vs cancel, room move vs booking, room type edit vs booking, duplicate room type name |

Checked by temporarily breaking the code: with no version check on create the last-room,
overlapping-dates and room-move races failed; with status updates that ignore the version the
confirm-vs-cancel race failed; with an open confirm endpoint the authorization matrix failed.
Race tests repeat several rounds, but they are probabilistic by nature.

Notes:

- The "more requests than rooms" test asserts that nothing is oversold and responses match the
  database, not that exactly N succeed: a request that keeps losing the race gives up after its
  retries with `409`.
- There is no idempotency yet: the same user sending a request twice for a room type with several free
  rooms gets two bookings. The test for repeated requests only covers the last room.
- The first run pulls the `postgres:17` image. Set `TESTCONTAINERS_RYUK_DISABLED=true` only if your
  environment cannot run the Ryuk cleanup container.

Invitations are covered by their authorization matrix, expiry, revocation, reuse and parallel acceptance;
forwarded headers by requests from a trusted and from an unknown peer.
Email tests replace the SMTP transport with one that records, run the sender themselves, and cover expiry,
retries, giving up, parallel senders and the daily limit under parallel requests.

## Web application (`frontend/`)

`npm test` runs Vitest without a browser or an API: stay dates, search parameters, result filtering and
paging, the return-path check after sign-in, token refresh (one call per token, no sign-out when the API is
down), error codes, cancellation rules, registration limits, the price calendar (months and date ranges), the
actions offered to a property's staff, partner form limits, and equal keys in both translation files.

`npm run test:e2e` runs two Playwright scenarios against a running database, API and web app. The traveler:
search, sign-up, booking, token refresh, payment, cancellation and sign-out. The partner: adding a property,
moderation, rooms and prices, check-in and check-out, the team, suspension, and pages that must not exist for
others. They are not part of CI yet (see
[frontend/README.md](../frontend/README.md)).

## Photos

Image processing is unit-tested, including all eight EXIF orientations and a file claiming an enormous size.
API tests keep files in memory (`InMemoryFileStorage`); `S3FileStorageTests` runs the real client against
SeaweedFS in a container.
