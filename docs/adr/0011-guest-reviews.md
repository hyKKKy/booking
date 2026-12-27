# ADR 0011: guest reviews

Status: accepted.

## Decision
- **Only after check-out, once per booking.** The booking is the proof of a real stay. The unique index on
  `Reviews.BookingId` enforces one review per stay, including for parallel requests; the service maps the violation to `409`.
- **Not by the hotel's own people.** Ratings order search results, so current members and those removed from the
  team (known from the audit trail) get `403`.
- **Published at once, moderated afterwards.** An admin can hide a review; the row stays, so it can be restored
  and the audit trail refers to something real. Hidden reviews are left out of the list and the average.
- **Average computed on read** from the visible rows. A denormalised counter would need to stay right across
  hide, restore and later edits; the table is indexed by hotel and read once per property page.
- **First name only** is public. The full name stays with the booking.
- **Reviews of a hotel that is not public** (pending, suspended) are visible only to its team and to admins, like the hotel.
- 1 to 5 whole stars, enforced by a CHECK constraint as well as by validation.

## Consequences
- No editing, deleting or replying yet.
- Search results show the average and count of visible reviews, computed with one grouped query. Sorting by
  rating happens in the web app, so it orders only the 100 cheapest results the API returns.
