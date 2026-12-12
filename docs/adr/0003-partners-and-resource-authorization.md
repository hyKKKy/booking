# ADR 0003: partners are hotel members, checked per resource

Status: accepted

## Context
Only a global admin could change the catalog or confirm a booking. A marketplace needs property owners and
managers who run their own hotels and see nothing of anyone else's.

## Decision
- A partner is a user with a row in `HotelMembers` (`HotelId`, `UserId`, `Owner` or `Manager`). There is no
  global partner role: rights belong to a pair of user and hotel.
- The check happens on the resource, after it is loaded, in one set of helpers (`PropertyAccessExtensions`)
  plus the booking queries. A caller who may not manage something gets `404`, the same as for a missing id.
  The one `403` is a manager asking to manage members: they already know the hotel exists.
- Admins pass every check.
- Membership is read from the database on each request, not put into the access token, so removing a member
  takes effect at once.
- Any signed-in user may add a hotel. It starts as `PendingReview` and is invisible to the public until an
  admin approves it; an admin can also suspend it.
- Changes to a hotel's members lock the hotel row, so two owners cannot remove each other and leave none.

## Consequences
- One database lookup per partner request; no claims to keep in step.
- Every new endpoint that touches a hotel's data must use these checks. The integration tests hold an
  authorization matrix for them.
- Owners add members directly by email, without an invitation the other person accepts.
- Suspending a hotel hides it and stops new bookings; existing bookings stay and can still be handled.
