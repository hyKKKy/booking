# API Specification

The full schema is in Swagger. This document describes access rules and response codes.
Field-level details of the catalog endpoints are in Swagger.

## Rate limiting and errors

Requests are limited per minute (fixed window). Over the limit the API answers `429` with a
`ProblemDetails` body and a `Retry-After` header (seconds).

| Area | Applies to | Counted per | Default |
|---|---|---|---|
| auth | `POST /api/auth/login`, `register`, `reset-password`, `change-password` (shared counter) | client IP address | 10 / min |
| session | `POST /api/auth/refresh`, `logout`, `logout-all` (shared counter) | client IP address | 30 / min |
| search | `GET /api/search/room-types` | client IP address | 60 / min |
| booking, writes | create, pay, cancel, confirm, check-in, check-out | signed-in user (IP address if not signed in) | 10 / min |
| booking, reads | `GET /api/bookings/my`, `GET /api/bookings/{id}`, its payment | signed-in user (IP address if not signed in) | 60 / min |
| partner writes | changes to hotels, room types, rooms, prices, members and invitations; previewing and accepting an invitation | signed-in user | 30 / min |
| webhook | `POST /api/payments/webhooks/{provider}` | client IP address | 600 / min |
| email | `POST /api/auth/email-confirmation`, `POST /api/auth/forgot-password` | signed-in user (IP address if not signed in) | 3 / min |

The limits come from the `RateLimiting` configuration section (`AuthPerMinute`, `SessionPerMinute`, `SearchPerMinute`,
`BookingWritePerMinute`, `BookingReadPerMinute`, `PartnerWritePerMinute`, `EmailPerMinute`); a value below 1 stops the application at startup.
IPv6 clients are counted per /64 network. Behind a proxy or the web server, the client address is read from
`X-Forwarded-For`, but only when the request comes from a proxy listed in `ForwardedHeaders:KnownProxies` or
`ForwardedHeaders:KnownNetworks` (CIDR). Any unhandled error returns `500` with a `ProblemDetails` body that holds only a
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
| `GET /api/auth/me` | signed-in user | `200` + user, with `emailConfirmed` | `401`, `404` user no longer exists |
| `POST /api/auth/email-confirmation` | signed-in user | `204`, a new link is emailed (nothing if already confirmed) | `401`, `409` 5 links already sent to the address today |
| `POST /api/bookings/{id}/review` | the guest of a checked-out booking, `{ "rating" 1-5, "comment" up to 1000 }` | `201` + review | `400` invalid, `401`, `403` the caller is or was in the hotel's team, `404` not the caller's booking, `409` not checked out, or already reviewed |
| `GET /api/bookings/{id}/review` | the guest | `200` + review | `401`, `404` none, or not the caller's booking |
| `GET /api/hotels/{hotelId}/reviews`, `.../reviews/summary` | anyone for a public hotel; its team and admins otherwise | `200` + visible reviews (newest first, first name only, `X-Total-Count`) / `{ count, average }` | `404` |
| `POST /api/reviews/{id}/hide`, `/restore` | admin | `204` | `401`, `403`, `404`, `409` already in that state |
| `GET /api/favorites` | signed-in user | `200` + saved hotels that are still public, newest first, `X-Total-Count` | `401` |
| `GET /api/favorites/{hotelId}` | signed-in user | `204` if saved | `401`, `404` not saved |
| `PUT /api/favorites/{hotelId}` | signed-in user | `204` (also if already saved) | `401`, `404` hotel missing or not public, `409` 200 saved already |
| `DELETE /api/favorites/{hotelId}` | signed-in user | `204` (also if not saved) | `401` |
| `GET /api/audit` | admin; query `hotelId`, `actorUserId`, `action`, `from`, `to`, paging | `200` + entries, newest first, `X-Total-Count` | `401`, `403` |
| `GET /api/hotels/{hotelId}/audit` | an owner of the hotel, or an admin; same filters (the route decides the hotel) | `200` + entries; people outside the hotel's team have no name or id, and `actorUserId` finds only team members | `401`, `403` manager, `404` not a member |
| `POST /api/auth/forgot-password` | anyone, `{ "email" }` | `204` for every address, registered or not; a link is emailed to a registered one | `400` missing or oversized value |
| `POST /api/auth/reset-password` | anyone with the emailed link, `{ "token", "newPassword" }` | `204`; the link works once, for 1 hour | `400` wrong, used or expired link, or a password that breaks the rules |
| `POST /api/auth/change-password` | signed-in user, `{ "currentPassword", "newPassword" }` | `200` + new tokens (every session is ended, a new one starts) | `400` wrong current password or invalid new one, `401` |
| `POST /api/auth/email-confirmation/confirm` | the account the link was made for, `{ "token" }` | `204` (also if already confirmed) | `400` wrong or expired link, `401` |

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
of the stay, cheapest first, at most 100. Each has `reviewCount` and `averageRating` (one decimal, `null` without
reviews) of its hotel. `400` for a missing or invalid parameter (city 2-100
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
| `POST /api/bookings` | signed-in user | `201` + booking | `400` invalid stay, `401`, `404` unknown room type, `409` sold out or price changed |
| `GET /api/bookings/my` | signed-in user | `200` list, newest first | `401` |
| `GET /api/bookings/{id}` | guest, hotel member or admin | `200` | `401`, `404` |
| `POST /api/bookings/{id}/cancel` | guest, hotel member or admin | `204` | `401`, `404`, `409` status does not allow it, or the guest's stay has started |
| `POST /api/bookings/{id}/confirm` | admin | `204` | `401`, `403` hotel member, `404`, `409` not pending or hold expired |
| `POST /api/bookings/{id}/check-in` | hotel member or admin | `204` | `401`, `404` unknown booking, or no such room of the booked type, `409` not confirmed, outside the stay or room occupied |
| `POST /api/bookings/{id}/check-out` | hotel member or admin | `204` | `401`, `404`, `409` not checked in |

Request body of `POST /api/bookings` (dates are `yyyy-MM-dd`):

```json
{ "roomTypeId": "...", "checkIn": "2030-05-01", "checkOut": "2030-05-04", "expectedTotal": 300.00 }
```

`expectedTotal` is optional: the total the guest was shown. If it no longer matches, nothing is booked and the
`409` response also holds `"code": "booking.price_changed"` and `"currentTotal"`. The price stored is always
the server's.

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
  "holdExpiresAt": "2030-04-01T10:15:00+00:00"
}
```

`status` is `Pending`, `Confirmed`, `Cancelled`, `CheckedIn`, `CheckedOut` or `Expired`. `roomId` is set at
check-in; `holdExpiresAt` only while pending. The check-in body is `{ "roomId": "..." }`.

`PUT /api/rooms/{id}` additionally returns `409` when the room cannot leave its current type
(see [business rules](BUSINESS_RULES.md)). `PUT /api/roomtypes/{id}` returns `409` when it loses
a race with another edit of the same room type.

## Payments

| Method and route | Access | Success | Errors |
|---|---|---|---|
| `POST /api/bookings/{id}/payment` | guest | `200` payment (the same one when repeated) | `401`, `404`, `409` not pending |
| `GET /api/bookings/{id}/payment` | guest, hotel member or admin | `200` | `401`, `404` |
| `POST /api/payments/webhooks/{provider}` | the provider, by signature | `200`, also for repeats | `401` bad or old signature, `404` unknown provider or payment |
| `POST /api/dev/bookings/{id}/pay` | guest, Development only | `204` | `401`, `404`, `409` |

```json
{ "id": "...", "bookingId": "...", "amount": 300.00, "currency": "UAH", "status": "RequiresAction", "checkoutUrl": "..." }
```

`checkoutUrl` is only given to the guest. The webhook is signed with the `X-Signature` header,
`t=<unix seconds>,v1=<hex HMAC-SHA256 of "t.body">`, keyed by `Payments:WebhookSecret`:

```json
{ "id": "evt_1", "type": "payment.succeeded", "paymentId": "...", "amount": 300.00, "currency": "UAH" }
```

The development endpoint stands in for the provider: it delivers a successful payment of the booking.

## Hotels and partners

"Member" is an owner or manager of the hotel concerned; admins can do everything a member can. A caller who may
not manage something gets `404`, as for an unknown id.

| Method and route | Access | Success | Errors |
|---|---|---|---|
| `GET /api/hotels`, `GET /api/hotels/{id}` | anyone (active hotels; members also read their own by id) | `200` | `404` |
| `GET /api/hotels?status=PendingReview` | admin, for the review queue | `200` | |
| `GET /api/hotels/my` | signed-in user | `200`, hotels they are a member of | `401` |
| `POST /api/hotels` | signed-in user | `201` + hotel | `400`, `401`, `403` email not confirmed, `409` 5 hotels already await review |
| `PUT /api/hotels/{id}` | member | `204` | `400`, `401`, `404` |
| `POST /api/hotels/{id}/approve`, `/suspend` | admin | `204` | `401`, `403`, `404`, `409` already in that status |
| `POST`, `PUT /api/roomtypes`; `GET`, `POST`, `PUT /api/rooms` | member (the room list shows only their rooms) | as before | `404` not theirs |
| `GET /api/hotels/{id}/bookings?status=` | member | `200`, latest arrivals first, paginated | `401`, `404` |
| `GET /api/hotels/{id}/members` | owner | `200` | `401`, `403` manager, `404` |
| `DELETE /api/hotels/{id}/members/{userId}` | owner | `204` | `403`, `404`, `409` last owner |
| `GET /api/hotels/{id}/invitations` | owner | `200`, open invitations without tokens | `401`, `403`, `404` |
| `POST /api/hotels/{id}/invitations` | owner | `201` + invitation with its token, shown only here; also emailed (`emailSent`) | `400`, `403` not an owner or email not confirmed, `404`, `409` already a member, or 20 invitations open |
| `DELETE /api/hotels/{id}/invitations/{invitationId}` | owner | `204` | `403`, `404` |
| `POST /api/invitations/preview` | the invited account | `200` hotel name, city, role | `400`, `401`, `404` wrong token or account, or expired |
| `POST /api/invitations/accept` | the invited account | `200` `{ "hotelId" }` | `400`, `401`, `403` email not confirmed, `404` wrong token or account, expired or used |
| `GET /api/roomtypes/{id}/prices?from=&to=` | member | `200`, overridden nights only | `400`, `404` |
| `PUT /api/roomtypes/{id}/prices` | member | `204` | `400`, `404` |
| `DELETE /api/roomtypes/{id}/prices?from=&to=` | member | `204` | `400`, `404` |

A hotel has a `timeZoneId`, an IANA name such as `Europe/Kyiv`. It is optional in `POST` (`UTC`) and in `PUT`
(unchanged); an unknown name is a `400`.

Invitation body: `{ "email": "...", "role": "Manager" }`; preview and accept take `{ "token": "..." }`. A refusal for an unconfirmed email is a `403`
with `"code": "email.not_confirmed"`. Price body: `{ "from": "2030-05-01", "to": "2030-05-04",
"price": 150.00 }`; `to` is not included. A hotel booking is a booking plus `guestName` and `guestEmail`, both
`null` once the booking is no longer active.

## Hotel photos

| Method and path | Who | Result |
|---|---|---|
| `GET /api/hotels/{hotelId}/photos` | anyone for an active hotel | `200` photos in the hotel's order; the team and admins also get unapproved ones |
| `GET /api/hotels/{hotelId}/photos/{photoId}/large`, `/thumbnail` | as above, per photo | `200 image/webp`; `404` when the caller may not see it |
| `POST /api/hotels/{hotelId}/photos` | team, admin | `multipart/form-data`, field `file`: `201`; `400` unusable file; `409` 20 photos already; `503` too many photos being processed |
| `PUT /api/hotels/{hotelId}/photos/order` | team, admin | `{ "photoIds": [...] }` with every photo once: `204`; `409` otherwise |
| `DELETE /api/hotels/{hotelId}/photos/{photoId}` | team, admin | `204` |
| `POST /api/hotels/{hotelId}/photos/{photoId}/approve`, `/reject` | admin | `204`; `409` already so |
| `GET /api/photos?status=Pending` | admin | paged moderation queue, oldest first |

Search results carry `coverPhotoId`, the hotel's first approved photo, or `null`.
Photo files have their own rate limit, `RateLimiting:MediaPerMinute` (default 600 per client address).
