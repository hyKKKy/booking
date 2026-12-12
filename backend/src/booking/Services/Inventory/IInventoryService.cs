namespace booking.Services.Inventory
{
    // Per-night room counters. Every method except EnsureDaysAsync must run inside the caller's
    // transaction, so the counters change together with the booking or room that caused the change.
    // Lock order: inventory rows always come last and in date order. Before them, bookings and room changes
    // lock the room type row; status changes hold only their booking row.
    public interface IInventoryService
    {
        // Creates the missing rows for the nights of a stay, in a short transaction of its own.
        Task EnsureDaysAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken);

        // Shared lock: bookings run side by side, but not while rooms of the type are being changed.
        Task LockRoomTypeForBookingAsync(Guid roomTypeId, CancellationToken cancellationToken);

        // Exclusive lock, taken before the number of rooms of the type changes.
        Task LockRoomTypeForRoomChangeAsync(Guid roomTypeId, CancellationToken cancellationToken);

        // Takes one room on every night of the stay. False when some night is full; the caller must roll back.
        Task<bool> TryHoldAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken);

        Task ConfirmHoldAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken);

        Task ReleaseHeldAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken);

        Task ReleaseBookedAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken);

        // Sets Total to the current number of rooms for today and later.
        // False when some night already has more bookings than that; the caller must roll back.
        Task<bool> TrySyncTotalsAsync(Guid roomTypeId, DateOnly today, CancellationToken cancellationToken);
    }
}
