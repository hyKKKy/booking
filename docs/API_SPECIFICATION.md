# API Specification

The full schema is in Swagger. This document describes access rules and response codes.
Only the auth, search and booking endpoints are documented so far.

## Rate limiting and errors

Requests are limited per minute (fixed window). Over the limit the API answers `429` with a
`ProblemDetails` body and a `Retry-After` header (seconds).

| Area | Applies to | Counted per | Default |
|---|---|---|---|
| auth | `POST /api/auth/login`, `POST /api/auth/register` (shared counter) | client IP address | 10 / min |
| session | `POST /api/auth/refresh`, `logout`, `logout-all` (shared counter) | client IP address | 30 / min |
| search | `GET /api/search/room-types` | client IP address | 60 / min |
| booking, writes | create, cancel, confirm, check-in, check-out | signed-in user (IP address if not signed in) | 10 / min |
| booking, reads | `GET /api/bookings/my`, `GET /api/bookings/{id}` | signed-in user (IP address if not signed in) | 60 / min |

The limits come from the `RateLimiting` configuration section (`AuthPerMinute`, `SessionPerMinute`, `SearchPerMinute`,
`BookingWritePerMinute`, `BookingReadPerMinute`); a value below 1 stops the application at startup.
IPv6 clients are counted per /64 network. Behind a reverse proxy the client address is the proxy's until
forwarded headers are configured with explicit known proxies. Any unhandled error returns `500` with a `ProblemDetails` body that holds only a
`traceId`; the exception text is logged, never returned.

## Pagination

These list endpoints are paginated: `GET /api/hotels`, `GET /api/roomtypes`, `GET /api/rooms` (admin) and
`GET /api/bookings/my`. Query parameters: `page` (from 1, default 1, at most 100000) and `pageSize`
(1-100, default 50). The body stays a plain array; the number of items across all pages is in the
`X-Total-Count` response header. A page past the end returns `200 []`. Invalid values return `400`.
The order is stable (name, then id; bookings newest first, then id), so pages do not overlap.
The search endpoint is not paginated; it returns at most 100 results.

## Auth

| Method and route | Access | Success | Errors |
|---|---|---|---|
| `POST /api/auth/register` | anyone | `201` + user (`Location`: `/api/auth/me`) | `400` invalid input, `409` email already used |
| `POST /api/auth/login` | anyone | `200` + tokens | `400` missing or oversized values, `401` wrong email, wrong password or locked account |
| `POST /api/auth/refresh` | anyone with a refresh token | `200` + new tokens | `400` missing value, `401` unknown, used, revoked or expired token |
| `POST /api/auth/logout` | anyone with a refresh token | `204` (also for unknown tokens) | `400` missing value |
| `POST /api/auth/logout-all` | signed-in user | `204` | `401` |
| `GET /api/auth/me` | signed-in user | `200` + user | `401`, `404` user no longer exists |

Register body: `name` (2-100 characters), `email` (valid, at most 254), `password` (at least 8 characters and at
most 72 bytes, not on the list of common passwords). Emails are stored and compared in lower case. New users always get the `RegularUser`
role; a `role` field in the request is ignored. Login answers the same `401` for an unknown email and for
a wrong password.

Tokens: `{ "accessToken": "...", "refreshToken": "...", "tokenType": "Bearer", "expiresIn": 900 }`.
The access token is a JWT that lasts 15 minutes. The refresh token lasts 14 days and works **once**: every
refresh returns a new one, but a login ends 30 days after it started, however often it is refreshed. Using an old one again ends that whole login, so a client must not send two
refreshes with the same token at the same time. `refresh` and `logout` take `{ "refreshToken": "..." }`.

After 5 wrong passwords the account is locked for 15 minutes; during that time the answer is the same
`401` as for a wrong password.

User response: `{ "id": "...", "name": "...", "email": "...", "role": "RegularUser" }`. It never contains
the password hash.

## Search

`GET /api/search/room-types?city=Lviv&checkIn=2030-05-01&checkOut=2030-05-04&guests=2`

Public. The city is trimmed and matched ignoring case. Returns the room types in that city that fit the guests and have a free room on every night
of the stay, cheapest first, at most 100. `400` for a missing or invalid parameter (city 2-100
characters, guests 1-10, stay rules from [business rules](BUSINESS_RULES.md)). Binding errors come
as `ValidationProblemDetails` (with `errors`), stay rule errors as `ProblemDetails` (with `detail`).

```json
[
  {
    "roomTypeId": "...",
    "roomTypeName": "Double",
    "capacity": 2,
    "description": null,
    "hotelId": "...",
    "hotelName": "Crown",
    "city": "Lviv",
    "address": "Main street 1",
    "availableRooms": 2,
    "totalPrice": 450.00,
    "nights": [
      { "date": "2030-05-01", "price": 100.00 },
      { "date": "2030-05-02", "price": 250.00 },
      { "date": "2030-05-03", "price": 100.00 }
    ]
  }
]
```

The answer is advisory: rooms can be taken a moment later, and `POST /api/bookings` checks again.

## Bookings

All endpoints require a JWT. Errors are returned as `ProblemDetails`.

| Method and route | Access | Success | Errors |
|---|---|---|---|
| `POST /api/bookings` | signed-in user | `201` + booking | `400` invalid stay, `401`, `404` unknown room type, `409` sold out |
| `GET /api/bookings/my` | signed-in user | `200` list, newest first | `401` |
| `GET /api/bookings/{id}` | owner or admin | `200` | `401`, `404` |
| `POST /api/bookings/{id}/cancel` | owner or admin | `204` | `401`, `404`, `409` status does not allow it |
| `POST /api/bookings/{id}/confirm` | admin | `204` | `401`, `403`, `404`, `409` not pending or hold expired |
| `POST /api/bookings/{id}/check-in` | admin | `204` | `400` room of another type, `401`, `403`, `404` unknown booking or room, `409` not confirmed, outside the stay or room occupied |
| `POST /api/bookings/{id}/check-out` | admin | `204` | `401`, `403`, `404`, `409` not checked in |

Request body of `POST /api/bookings` (dates are `yyyy-MM-dd`):

```json
{ "roomTypeId": "...", "checkIn": "2030-05-01", "checkOut": "2030-05-04" }
```

Booking response:

```json
{
  "id": "...",
  "roomTypeId": "...",
  "checkIn": "2030-05-01",
  "checkOut": "2030-05-04",
  "roomId": null,
  "status": "Pending",
  "totalPrice": 300.00,
  "createdAt": "2030-04-01T10:00:00+00:00",
  "holdExpiresAt": "2030-04-02T10:00:00+00:00"
}
```

`status` is `Pending`, `Confirmed`, `Cancelled`, `CheckedIn`, `CheckedOut` or `Expired`. `roomId` is set at
check-in; `holdExpiresAt` only while pending. The check-in body is `{ "roomId": "..." }`.

`PUT /api/rooms/{id}` additionally returns `409` when the room cannot leave its current type
(see [business rules](BUSINESS_RULES.md)). `PUT /api/roomtypes/{id}` returns `409` when it loses
a race with another edit of the same room type.
