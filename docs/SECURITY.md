# Security

> Partly filled in. Authentication, roles and resource ownership checks are still to be described here.

## Rate limiting (implemented)

Fixed one-minute windows, in memory, per application instance. Limits and counters are listed in
`docs/API_SPECIFICATION.md` ("Rate limiting and errors"). Unhandled errors return a `500`
`ProblemDetails` with a `traceId` only; exception details go to the log.

Known limitations (planned work):

- **No per-account throttling.** Login attempts are counted per IP address, so an attacker who rotates
  addresses can still guess passwords for one account. Identity lockout or a failed-login limiter per
  email (with backoff, not a hard lockout) is planned.
- **Shared addresses share a counter.** Behind a reverse proxy, a Unix socket, or carrier NAT many users
  have the same address; one abuser can then block login for all of them. Forwarded headers with
  explicit known proxies must be configured before deploying behind a proxy.
- **Per instance.** Counters live in memory; scaling out needs a shared store (Redis) or limits at the proxy.
- A fixed window allows a short double burst at a window boundary.
- Anonymous catalog reads (`/api/hotels`, `/api/roomtypes`) are paginated but not rate limited.
- Pending bookings still hold inventory and do not expire; per-user write limits only slow abuse down.
