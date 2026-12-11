# API Specification

The full schema is in Swagger. This document describes access rules and response codes.
Only the auth, search and booking endpoints are documented so far.

## Auth

| Method and route | Access | Success | Errors |
|---|---|---|---|
| `POST /api/auth/register` | anyone | `201` + user (`Location`: `/api/auth/me`) | `400` invalid input, `409` email already used |
| `POST /api/auth/login` | anyone | `200` + `{ "token": "..." }` | `400` missing or oversized values, `401` wrong email or password |
| `GET /api/auth/me` | signed-in user | `200` + user | `401`, `404` user no longer exists |

Register body: `name` (2-100 characters), `email` (valid, at most 254), `password` (at least 8 characters and at
most 72 bytes). Emails are stored and compared in lower case. New users always get the `RegularUser`
role; a `role` field in the request is ignored. Login answers the same `401` for an unknown email and for
a wrong password.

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
| `POST /api/bookings` | signed-in user | `201` + booking | `400` invalid stay, `401`, `404` unknown room type, `409` sold out or concurrent booking |
| `GET /api/bookings/my` | signed-in user | `200` list, newest first | `401` |
| `GET /api/bookings/{id}` | owner or admin | `200` | `401`, `404` |
| `POST /api/bookings/{id}/cancel` | owner or admin | `204` | `401`, `404`, `409` status does not allow it |
| `POST /api/bookings/{id}/confirm` | admin | `204` | `401`, `403`, `404`, `409` not pending |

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
  "status": "Pending",
  "totalPrice": 300.00,
  "createdAt": "2030-04-01T10:00:00+00:00"
}
```

`PUT /api/rooms/{id}` additionally returns `409` when the room cannot leave its current type
(see [business rules](BUSINESS_RULES.md)). `PUT /api/roomtypes/{id}` returns `409` when it loses
a race with a new booking.
