# Business Rules

## Stay

- A stay is the half-open interval `[CheckIn, CheckOut)`: the check-out day is not a night.
- `CheckOut` is after `CheckIn`; a stay is at most 30 nights.
- `CheckIn` cannot be in the past. "Today" is the UTC date (property time zones are planned).

## Price

- Each night costs the price override for that date, or the room type's base price.
- The total is calculated by the server and stored with the booking; later price changes do not affect it.

## Availability

- A booking reserves a room **type**. A specific room is assigned at check-in (planned).
- Active statuses occupy a room: `Pending`, `Confirmed`, `CheckedIn`.
- Available rooms = rooms of the type − the highest number of active bookings on any single night of the stay.

## Search

- A room type is listed when its hotel is in the requested city (spaces around the name ignored, case ignored), its capacity is at
  least the number of guests, it has at least one room, and at least one room is free on every night.
- `availableRooms` is the number of rooms free on every night of the stay.
- Prices are listed per night and use the same rule as booking (override for the date, else base price).
- Results are ordered by total price, then hotel name, then room type name, and cut off at 100.

## Booking statuses

| From | To | Who |
|---|---|---|
| (new) | `Pending` | any signed-in user |
| `Pending` | `Confirmed` | admin |
| `Pending`, `Confirmed` | `Cancelled` | the booking's owner or an admin |

`CheckedIn` and `CheckedOut` exist in the model; their transitions are planned.
A user who asks for another user's booking is told it does not exist.

## Changing a room's type

Rejected when either of these is true for bookings that have not ended yet:

- the room is assigned to an active booking;
- without this room, the current type would have fewer rooms than its busiest night needs.

## Concurrency

- Creating a booking updates the room type row, which checks its `RowVersion` (the PostgreSQL `xmin` column). Of two requests that
  read the same version only one commits; the other recalculates, up to 3 attempts.
- Moving a room out of a type uses the same check, so it cannot race with a new booking.
- `Booking.RowVersion` makes concurrent status changes safe: a change based on an outdated status fails.

## Not enforced yet

- `Pending` bookings never expire, and there is no limit per user or on how far ahead a stay starts.
- Confirmation and cancellation check only the status, not the dates, so a past stay can still be changed.
