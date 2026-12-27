# Business Rules

## Hotels and partners

- Any signed-in user can add a hotel and becomes its owner. It waits as `PendingReview` until an admin approves it.
  A hotel added by an admin is active at once and has no members until one is added.
- Only `Active` hotels are shown to the public, found by search and bookable. Admins approve and suspend. Bookings
  of a suspended hotel stay as they are.
- Owners and managers change the hotel, its room types, rooms and prices, and handle its bookings.
- When a member changes an active hotel's name, address or city, it goes back to `PendingReview` and is hidden
  until approved again. Existing bookings stay.
- A partner can have at most 5 hotels waiting for review, counted by who added them.
- Only owners (and admins) invite and remove members. A hotel cannot lose its last owner.
- People join a team by accepting an invitation: it takes the link and an account with the invited email, lasts
  7 days and works once. A new invitation to the same email replaces the old; at most 20 are open per hotel.
- Adding a property, inviting and accepting an invitation need a confirmed email (admins are exempt from the
  first two). An invitation is emailed to the invited address, and the owner also gets the link.
- Removing a member cancels the invitations they sent or received for that hotel.
- A hotel sees the guest's name and email only while the booking is active.

## Photos

- A signed-in user can save up to 200 public hotels. Saving twice or removing an unsaved hotel is not an error. A hotel that stops being public disappears from the list but stays saved, and returns if it becomes public again.
- A guest can review a stay once, after check-out: a rating from 1 to 5 and an optional comment of up to 1000 characters. Reviews appear at once under the hotel with the guest's first name only. An admin can hide a review (and restore it); hidden reviews do not count towards the average. Hosts cannot edit or answer reviews yet. A hotel's owners and managers, including former ones, cannot review it.
- A hotel has at most 20 photos, in an order its team chooses.
- A file is a JPEG, PNG or WebP of at most 8 MB, at least 600 px on the long side and 400 px on the short one,
  and at most 50 megapixels (25 for PNG, which cannot be decoded scaled down).
- A partner's photo is `Pending` until an admin approves or rejects it; the hotel stays published meanwhile.
  An admin can reject an approved photo later. An admin's own upload is approved at once.
- Guests see approved photos of active hotels only. The first of them is the cover.

## Stay

- A stay is the half-open interval `[CheckIn, CheckOut)`: the check-out day is not a night.
- `CheckOut` is after `CheckIn`; a stay is at most 30 nights.
- A hotel has at most 50 room types and 500 rooms. A partner changing a hotel's name, address, city or description, or a room type's name or description, sends an approved hotel back to review; an admin's change does not.
- `CheckIn` cannot be in the past. "Today" is the date at the hotel, in its time zone; the same date decides
  cancellation by the guest, check-in, check-out and which nights can still be priced.
- A hotel has an IANA time zone (`UTC` until one is set). Changing it does not send the hotel back to review.
- Search accepts a date that is still today somewhere on Earth, then leaves out the hotels where it is past.

## Price

- Each night costs the price override for that date, or the room type's base price.
- Members set or remove overrides for a range of nights, today or later, at most 366 days at a time, with up to
  two decimals. Prices can be set at most 730 days ahead.
- The total is calculated by the server and stored with the booking; later price changes do not affect it.

## Availability

- A booking reserves a room **type**. A specific room is assigned at check-in.
- Active statuses occupy a room: `Pending`, `Confirmed`, `CheckedIn`.
- Every night has counters per room type: total rooms, booked (confirmed, checked in) and held (pending). A night
  never has more booked and held rooms than it has rooms.
- Available rooms = the lowest number of free rooms on any night of the stay.

## Holds

- A `Pending` booking holds its room for 15 minutes (`Bookings:HoldMinutes`). Within half a minute after the
  deadline it becomes `Expired` and the room is free again. An admin cannot confirm it past the deadline.

## Payments

- Only the guest starts a payment, for a `Pending` booking. The amount is the booking's total. A booking has one
  payment; a declined card is retried on it until the hold expires.
- A signed event of the provider confirms the booking. It counts while the booking is still `Pending`.
- Payment statuses: `RequiresAction`, `Succeeded`, `NeedsReview`, `RefundPending`, `Refunded`. `NeedsReview` means
  the provider reported another amount: the booking is not confirmed and a person has to settle it.
- The full amount is refunded when a paid booking is cancelled (by anyone), and when a payment arrives for a
  booking that is cancelled, expired or already confirmed by an admin. There are no cancellation fees yet, so from the
  check-in date a guest asks the hotel to cancel.
- Refunds are sent within half a minute and repeated until the provider accepts them.
- All prices are in one currency (`Payments:Currency`, `UAH`).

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
| `Pending` | `Confirmed` | the payment provider's event, or an admin before the hold deadline |
| `Pending` | `Expired` | the system, at the hold deadline |
| `Pending`, `Confirmed` | `Cancelled` | the guest who booked, the hotel's members or an admin; a guest cannot cancel a `Confirmed` booking from the check-in date on |
| `Confirmed` | `CheckedIn` | the hotel's members or an admin, on a day of the stay |
| `CheckedIn` | `CheckedOut` | the hotel's members or an admin |

## Check-in and check-out

- Check-in assigns a room of the booked type. A room holds one checked-in booking at a time.
- Check-in is possible from the check-in date to the last night.
- Checking out early frees the nights from today on. The stored price does not change and nothing is refunded.
A user who asks for another user's booking is told it does not exist.

## Changing a room's type

Rejected when either of these is true for bookings that have not ended yet:

- the room is assigned to an active booking (a checked-in guest counts even after the planned check-out day);
- without this room, the current type would have fewer rooms than some night has booked and held.

## Concurrency

- A booking takes its rooms with one conditional update of the night counters, in the same transaction that
  inserts it. The database also refuses an oversold night (CHECK constraint).
- Bookings of one room type run side by side; changing the number of its rooms waits for them, and they wait for it.
- `Booking.RowVersion` (the PostgreSQL `xmin` column) makes concurrent status changes safe: a change based on an
  outdated status fails, so a room cannot be released twice.

## Not enforced yet

- There is no limit per user on pending bookings, or on how far ahead a stay starts.
- Confirmation and cancellation do not check the stay dates, so a past stay can still be changed.
- There is no no-show status. A guest who stays past the check-out date keeps the room number occupied, but the
  extra night is not counted as sold.
