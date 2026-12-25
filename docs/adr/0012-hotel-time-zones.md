# ADR 0012: hotel time zones

Status: accepted.

## Context
"Today" was the UTC date. East of Greenwich a guest could book a night that was already over at the hotel;
west of it, tonight could be refused.

## Decision
- **A hotel stores an IANA time zone name**, not an offset, so daylight saving is handled by the time zone data.
- **Stay dates stay plain dates.** Only "today" depends on the zone, so no stored booking changes.
- **Existing hotels get `UTC`**, which keeps their behaviour until the partner picks a zone.
- **Search** first rejects dates that are past everywhere (UTC-12), then filters each hotel by its own date.
- **An unknown stored name falls back to UTC** instead of failing every booking. The API refuses unknown names.

## Consequences
- The host needs time zone data; the Debian and Ubuntu based .NET images include it.
- Hold expiry and timestamps are moments, not dates, and remain in UTC.
- After a change of zone, "today" moves at once; existing bookings keep their dates.
