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
  who knows an email can lock that account for 15 minutes.
- The common-password list is a fixed top list, not a full breach database, and does not catch passwords built
  from the user's name or email.
- Anyone signed in can add hotels (hidden until reviewed, at most 5 waiting). Room types, rooms and price rows per
  hotel are bounded only by the write limit.
- The description, room type names and room type descriptions of an approved hotel change without a new review.
- A suspended hotel's members keep managing it, including its guests' names and emails.
- Payments use a fake provider: no money moves. The webhook is authenticated by its signature; without
  `Payments:WebhookSecret` a random one is made at startup, so outside requests are refused. The secret belongs
  in User Secrets or the environment.
- The webhook is not rate limited; its body is limited to 64 KB.
- An owner can add any registered user by email without that user accepting, and learns whether an email is
  registered and the user's name. An invitation the user accepts would close this.
- No audit trail of who confirmed, cancelled or changed what.
- No email confirmation, password reset or password change yet. Logging out does not cancel an access
  token that was already issued (at most 15 minutes).
- **Shared addresses share a counter.** Behind a reverse proxy, a Unix socket, or carrier NAT many users
  have the same address; one abuser can then block login for all of them. Forwarded headers with
  explicit known proxies must be configured before deploying behind a proxy.
- **Per instance.** Counters live in memory; scaling out needs a shared store (Redis) or limits at the proxy.
- A fixed window allows a short double burst at a window boundary.
- Anonymous catalog reads (`/api/hotels`, `/api/roomtypes`) are paginated but not rate limited.
- Pending bookings hold inventory until they expire (15 minutes by default) and there is no cap per user; write
  limits only slow down an account that blocks rooms.
