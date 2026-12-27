# ADR 0010: audit trail

Status: accepted.

## Context
Nothing recorded who confirmed or cancelled a booking, who changed prices, or who approved a hotel. Disputes
and moderation could not be reconstructed.

## Decision
- **One append-only table**, `AuditEntries`, with the actor, an action code, the target, the hotel it concerns and
  a short detail. No foreign keys: the trail must survive deleted users and hotels.
- **Explicit calls, not change tracking.** Services call `IAuditLog.Record` where a person decides something. Most
  changes in this code base are single SQL statements (counters, prices, deletes), which tracking would miss, and
  the actor is not known to the data layer.
- **Same transaction.** `Record` only adds the row to the unit of work; the caller's `SaveChanges` writes it with the
  change. Paths that change data with one statement open a transaction and save the record inside it.
- **No personal data.** Details are field names and status changes. Email addresses and typed text stay out, so the
  table can be read by hotel owners and kept without a retention scheme for personal data.
- **Two views.** Admins read all; owners read their hotel's trail (managers do not: it shows who did what in the team). The owners' view names the team only, because a guest who
  cancels also appears in the trail.

## Consequences
- A new action that forgets to call `Record` is silently missing; the tests cover the actions listed in
  `AuditActions`.
- The table grows without bound; archiving is future work.
- Retries after a conflict record again only if the change is made again.
