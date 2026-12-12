# ADR 0002: per-night inventory counters and expiring holds

Status: accepted

## Context
Availability was computed from the bookings on every request: rooms of the type minus the busiest night.
Two bookings could not be allowed to read the same state, so every booking updated the room type row and
checked its `xmin`. That had three costs: bookings of one room type competed even when many rooms were
free (the loser retried and could give up with `409`), nothing in the database stopped an oversold night,
and `Pending` bookings held a room forever.

## Decision
- Table `InventoryDays`: `(RoomTypeId, Date)` with `Total`, `Booked`, `Held` and
  `CHECK (Booked + Held <= Total)`. Rows are created when a night is first booked; a missing row means
  every room is free. Availability and search read these counters.
- Creating a booking takes one room per night with a conditional `UPDATE` in the same transaction as the
  insert. A `Pending` booking is *held* until a deadline (24 hours by default, `Bookings:HoldMinutes`),
  confirmation moves it to *booked*, cancellation and expiry release it.
- A `BackgroundService` expires overdue holds every 30 seconds. No job library: the work is one query and
  is safe to repeat or to run on several instances, because each booking changes under its `xmin`.
- Lock order: inventory rows are always taken last, by date. Status changes (confirm, cancel, expire,
  check-out) take the booking row before them; nothing waits for a booking row while holding inventory
  rows. Creating and moving lock the room type first. Bookings lock the room type
  `FOR SHARE` (they run side by side), room creation and moves lock it `FOR NO KEY UPDATE`, so the number
  of rooms cannot change while a booking is being made.
- A partial unique index allows one `CheckedIn` booking per room.

## Consequences
- Requests for different rooms of one type all succeed; there is no retry loop any more.
- Overselling is refused by the database even if the application has a bug.
- The counters are a second record of what the bookings say. Every status change must update both in one
  transaction, and anything that writes bookings directly (scripts, test seeds) must do the same.
- A booking costs one row per night, at most 30.
- A hold can stay counted up to one sweep interval after its deadline. Confirmation checks the deadline
  itself, so an overdue booking cannot be confirmed.
- `Total` of past nights is not updated when rooms move; only today and later is kept correct.
- When payments arrive, the hold becomes minutes long and the webhook replaces the admin confirmation.
