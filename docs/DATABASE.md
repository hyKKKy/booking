# Database

PostgreSQL 17 through Npgsql and EF Core. Locally it runs in Docker (`docker compose up -d db`).
The connection string comes from user secrets or the `ConnectionStrings__DefaultConnection`
environment variable; it is not stored in the repository.

## Tables

| Table | Notes |
|---|---|
| `Users` | unique `Email`; `Role` stored as text |
| `Hotels` | `Status` is text: `Active`, `PendingReview`, `Suspended`; `CreatedByUserId` (nullable), indexed |
| `HotelMembers` | key `(HotelId, UserId)`; `Role` is text: `Owner`, `Manager`; index on `UserId` |
| `HotelInvitations` | unique `TokenHash` (SHA-256) and `(HotelId, Email)`; `Role` is text; `ExpiresAt` |
| `Favorites` | key `(UserId, HotelId)`; `CreatedAt`; index `(UserId, CreatedAt)`; cascade with the user and the hotel |
| `Reviews` | unique `BookingId` (one review per stay); `HotelId`, `UserId`, `Rating` (CHECK 1-5), `Comment` (<= 1000), `CreatedAt`, `Hidden`; index `(HotelId, CreatedAt)`; restrictive foreign keys |
| `AuditEntries` | append-only; `At`, `ActorUserId?`, `Action`, `TargetType`, `TargetId`, `HotelId?`, `Details?` (no foreign keys, so records outlive users and hotels); indexes on `At`, `(HotelId, At)`, `(ActorUserId, At)` |
| `PasswordResets` | key `UserId` (one open link per account); unique `TokenHash` (SHA-256); `ExpiresAt` |
| `EmailConfirmations` | key `UserId` (one open link per account); unique `TokenHash` (SHA-256); `ExpiresAt` |
| `EmailMessages` | the email queue: `Body` is erased once sent or given up; index on `(Recipient, Kind, CreatedAt)` and on `NextAttemptAt` for unsent rows; finished rows are deleted after 7 days |
| `RoomTypes` | unique `(HotelId, Name)`; `BasePrice` is `numeric(18,2)` |
| `Rooms` | belong to a room type |
| `PriceOverrides` | unique `(RoomTypeId, Date)`; `Date` is `date` |
| `Bookings` | `CheckIn`/`CheckOut` are `date`, `CreatedAt` is `timestamptz`, `Status` is text, `TotalPrice` is `numeric(18,2)`; index on `(RoomTypeId, CheckIn, CheckOut)`; `HoldExpiresAt` indexed for pending rows; unique `RoomId` among `CheckedIn` rows |
| `Payments` | unique `BookingId` and `(Provider, ProviderPaymentId)`; `Amount` is `numeric(18,2)`; `Status` is text; `xmin` |
| `WebhookEvents` | key `(Provider, EventId)`: processed provider events |
| `InventoryDays` | key `(RoomTypeId, Date)`; `Total`, `Booked`, `Held`; `CHECK (Booked + Held <= Total)`, none negative |

Deleting a hotel removes its room types, rooms and price overrides, unless a booking exists:
bookings block the deletion of a user, room type or room (`Restrict`), so the delete fails with
SQLSTATE `23503`.

`HotelPhotos` holds the status, order and size of each photo (indexes `(HotelId, Position)` and
`(Status, CreatedAt)`, `xmin` against parallel decisions, deleted with its hotel). The files are in object storage
under `hotels/{hotelId}/{photoId}/`. Uploads and reordering lock the hotel row, so the limit of 20 holds.

## Text column sizes

Hotel `Name` 100, `Address` 200, `City` 100, `Description` 500, `TimeZoneId` 64 (default `UTC`); room type `Name` 50, `Description` 200;
room `Number` 6. These are `varchar(n)` columns with the same limits as the API validation
(`Common/ValidationLimits.cs`), so the database refuses longer text even if it does not come through
the API (SQLSTATE `22001`). User `Name` 100 and `Email` 254.

## Concurrency

`RoomType.RowVersion` and `Booking.RowVersion` are mapped to the PostgreSQL `xmin` system column
(`uint`, `IsRowVersion()`). Every update checks `WHERE xmin = <value read earlier>`; when no row
matches, EF throws `DbUpdateConcurrencyException`. The migration lists `xmin`, but Npgsql emits no
DDL for system columns, so no real column is created.

Inventory counters are changed with explicit row locks. To avoid deadlocks, `InventoryDays` rows are always
locked last and in date order: after the room type row (`FOR SHARE` for bookings, `FOR NO KEY UPDATE` for room
changes) or after the booking row (status changes).
See [ADR 0002](adr/0002-per-night-inventory-and-holds.md).

Migration `AddInventoryDays` counts the existing bookings (tonight and later) into `InventoryDays`, and
`AddBookingHolds` gives pending ones 24 hours. The first fails on data that is already oversold; this query, run before migrating, lists
such nights (it should return nothing):

```sql
SELECT b."RoomTypeId", night::date AS night, count(*) AS bookings,
       (SELECT count(*) FROM "Rooms" r WHERE r."RoomTypeId" = b."RoomTypeId") AS rooms
FROM "Bookings" b
CROSS JOIN LATERAL generate_series(
    b."CheckIn"::timestamp, b."CheckOut"::timestamp - interval '1 day', interval '1 day') AS night
WHERE b."Status" IN ('Pending', 'Confirmed', 'CheckedIn') AND night::date >= (now() AT TIME ZONE 'UTC')::date
GROUP BY b."RoomTypeId", night::date
HAVING count(*) > (SELECT count(*) FROM "Rooms" r WHERE r."RoomTypeId" = b."RoomTypeId");
```

## Errors

A unique index violation is SQLSTATE `23505` (`PostgresException.SqlState`).

## Migrations

```bash
cd backend/src/booking
dotnet ef migrations add <Name>
dotnet ef database update
```

The earlier SQL Server migrations were deleted and replaced by one `InitialCreate`; there is no
data migration, so an existing LocalDB database is not carried over.

## Differences from SQL Server

- Text comparison is case-sensitive. User emails are lower-cased by the API before they are stored
  and compared, and a CHECK constraint (`"Email" = lower("Email")`) makes the database refuse anything else. Room type names that differ only in case are still different.
- `DateTimeOffset` values are stored in UTC, and Npgsql refuses to write one with a non-zero offset.
  Use `TimeProvider.GetUtcNow()` or `DateTimeOffset.UtcNow`.

## Identity and refresh tokens

Users are Identity users stored in `Users` (with `UserClaims`, `UserLogins`, `UserTokens`, unused so far).
`RefreshTokens` holds the hash, user, family, creation, expiry, use and revocation times; `TokenHash` is unique.
Migration `AddIdentityAndRefreshTokens` fills the Identity columns for accounts that already existed.
