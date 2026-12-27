# Security

> Partly filled in.

## Authorization (implemented)

Rights on a hotel come from membership in it (owner or manager), checked on the loaded resource on every request;
foreign resources answer `404`. Admins are a global role carried in the access token. See
`adr/0003-partners-and-resource-authorization.md`.

## Accounts and sessions (implemented)

ASP.NET Core Identity stores users; passwords are BCrypt hashes. See `adr/0001-identity-and-refresh-tokens.md`
for tokens, rotation, reuse detection and lockout.
Registration refuses well-known passwords (ignoring case), using a list embedded in the application, so no
password is sent to another service. Refresh tokens are stored as hashes only. The client is
expected to keep them out of reach of page scripts (an HttpOnly cookie set by the web app's server side).

## Email confirmation (implemented)

Adding a property, inviting and accepting an invitation need a confirmed email, read from the database on each
request. Confirming takes the emailed link and a sign-in to the same account. Only a hash of the token is stored;
it works once, for 24 hours. At most 5 emails of a kind reach one address per day, and a user may ask for a new
link 3 times a minute. Registration and invitations accept a bare address only, not `name <address>`.
The mail server connection can be unencrypted only in Development. See `adr/0007-email-confirmation-and-outbox.md`.

## Audit trail (implemented)

Who confirmed, cancelled, checked in or out a booking, created or changed a hotel, room type, room or prices,
moderated a hotel or photo, changed a team or an invitation, and reset or changed a password is stored in
`AuditEntries`. A record is added in the same transaction as the change it describes, so a change without its
record (or the reverse) cannot be committed. Records hold field names and status changes, never values typed by
users or email addresses. Admins read everything (`GET /api/audit`); a hotel's owners read that hotel's trail, where only current and removed members of its team are named: guests
and platform staff appear without a name or id, and filtering by their id finds nothing.
Rows are never updated or deleted by the application. Not recorded: guest bookings being created, payment events,
and the system expiring holds. See `adr/0010-audit-trail.md`.

Other limits added with it: at most 50 room types and 500 rooms per hotel (checked under the hotel's row lock),
a rate limit on the payment webhook (600 per minute per address), and a partner's change to a hotel's description,
or to a room type's name or description, sends an approved hotel back to review like a change of name or place.

## Password reset and change (implemented)

`forgot-password` answers `204` for every address, so it cannot be used to find registered ones (the work done
differs slightly, so timing can still tell). The link is a one-time token in the same style as email confirmation:
32 random bytes, only the SHA-256 hash stored, one open link per account, valid 1 hour, and it follows `#` so it
stays out of logs. Using it needs no sign-in, because the mailbox is the proof. It sets the password, confirms the
address, ends a lockout, deletes any other open link and revokes every refresh token. That also takes back an
address someone else registered. `change-password` needs the current password; wrong guesses count towards the
same lockout as sign-in attempts. It revokes every refresh token and issues a new one for the caller. A sign-in that was still checking the old
password gets no session: the security stamp is compared again under the user's lock. New passwords
follow the registration rules (`PasswordRules`). Access tokens already issued still work for up to 15 minutes.
See `adr/0009-password-reset-and-change.md`.

## Uploaded photos (implemented)

The format is read from the file's content, the pixel count is checked before decoding, and only re-encoded
copies are stored, so metadata and hidden content do not survive. Storage keys are made from ids, never from a
file name. The bucket is private: an unapproved photo is served only to the hotel's team and admins, and others
get `404`.

Two images are processed at once per instance; a request that waits longer than 8 seconds gets `503`, and a file
is read into memory only when its turn comes, after the caller's right to add it is checked. Uploads go through
their own route of the web server, which checks the origin, the session and the length and streams the body on, so
large bodies are not accepted anywhere else. Photo requests are limited per client address: without
`TRUSTED_PROXY_HOPS` and `ForwardedHeaders` all visitors share one limit. See `adr/0008-hotel-photos.md`.

## Client addresses (implemented)

`X-Forwarded-For` can be written by anyone. The API reads it only from the proxies named in
`ForwardedHeaders:KnownProxies` / `KnownNetworks` (none by default; the local machine in Development), and the
web server forwards only the entry added by its own reverse proxy (`TRUSTED_PROXY_HOPS`). That setting is only
safe when the web server cannot be reached around the proxy. See
`adr/0006-team-invitations-and-trusted-proxies.md`.

## Web application (implemented)

Tokens live only in `HttpOnly` cookies and are used by the Next.js server; the browser never calls the API.
The return path after sign-in must be a path inside the application. Responses carry a Content Security
Policy, `nosniff` and a referrer policy. See `adr/0005-web-app-backend-for-frontend.md`.

## Rate limiting (implemented)

Fixed one-minute windows, in memory, per application instance. Limits and counters are listed in
`docs/API_SPECIFICATION.md` ("Rate limiting and errors"). Unhandled errors return a `500`
`ProblemDetails` with a `traceId` only; exception details go to the log.

Known limitations (planned work):

- **Lockout can be abused.** Account lockout stops password guessing from rotating addresses, but anyone
  who knows an email can lock that account for 15 minutes. The owner can end it with a password reset.
- The common-password list is a fixed top list, not a full breach database, and does not catch passwords built
  from the user's name or email.
- Anyone signed in can add hotels (hidden until reviewed, at most 5 waiting).
- A suspended hotel's members keep managing it, including its guests' names and emails.
- Payments use a fake provider: no money moves. The webhook is authenticated by its signature; without
  `Payments:WebhookSecret` a random one is made at startup, so outside requests are refused. The secret belongs
  in User Secrets or the environment.
- The webhook body is limited to 64 KB.
- Registration still answers `409` for a taken email, so it can be used to test whether an email is registered
  (within the sign-in limit).
- Email links are secrets. Their tokens follow `#`, so they are not sent to servers or logged. An unsent email
  holds its link in the database until it is sent or given up.
- Someone can register another person's address. The account stays unconfirmed; its owner takes it back with a
  password reset, which confirms the address.
- The daily limit per address can be used up by others, delaying a real email to it by a day.
- The limit counts addresses as written. `name+tag@` variants of one mailbox each get their own, so only the
  sign-in limit per client address bounds them.
- Logging out or changing the password does not cancel an access token that was already issued (at most 15 minutes).
- **Shared addresses share a counter.** Behind carrier NAT many users have the same address. Behind a proxy or
  the web server they do too, until `ForwardedHeaders` (API) and `TRUSTED_PROXY_HOPS` (web) are configured;
  a deployment must set both.
- **Per instance.** Counters live in memory; scaling out needs a shared store (Redis) or limits at the proxy.
- A fixed window allows a short double burst at a window boundary.
- Anonymous catalog reads (`/api/hotels`, `/api/roomtypes`) are paginated but not rate limited.
- Pending bookings hold inventory until they expire (15 minutes by default) and there is no cap per user; write
  limits only slow down an account that blocks rooms.
