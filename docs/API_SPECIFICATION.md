# API Specification

The full schema is in Swagger. This document describes access rules and response codes.
Only the booking endpoints are documented so far.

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
