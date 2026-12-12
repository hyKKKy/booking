using booking.Data;
using booking.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace booking.Services.Inventory
{
    public class InventoryService : IInventoryService
    {
        private readonly AppDbContext _context;

        public InventoryService(AppDbContext context)
        {
            _context = context;
        }

        public async Task EnsureDaysAsync(
            Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken)
        {
            // Committed before the booking transaction starts. That one only locks rows in date order,
            // so inserting and locking can never wait for each other in a circle.
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await LockRoomTypeForBookingAsync(roomTypeId, cancellationToken);

            int nights = checkOut.DayNumber - checkIn.DayNumber;
            await _context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "InventoryDays" ("RoomTypeId", "Date", "Total", "Booked", "Held")
                SELECT {roomTypeId}, {checkIn}::date + night,
                       (SELECT count(*) FROM "Rooms" WHERE "RoomTypeId" = {roomTypeId}), 0, 0
                FROM generate_series(0, {nights} - 1) AS night
                ORDER BY night
                ON CONFLICT DO NOTHING
                """, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        public Task LockRoomTypeForBookingAsync(Guid roomTypeId, CancellationToken cancellationToken) =>
            _context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "RoomTypes" WHERE "Id" = {roomTypeId} FOR SHARE""", cancellationToken);

        // NO KEY UPDATE: blocks bookings (FOR SHARE) but not the foreign key checks of unrelated writes.
        public Task LockRoomTypeForRoomChangeAsync(Guid roomTypeId, CancellationToken cancellationToken) =>
            _context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "RoomTypes" WHERE "Id" = {roomTypeId} FOR NO KEY UPDATE""", cancellationToken);

        public async Task<bool> TryHoldAsync(
            Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken)
        {
            await LockDaysAsync(roomTypeId, checkIn, checkOut, cancellationToken);

            // Check and increment in one statement: there is no moment between them.
            int updated = await Days(roomTypeId, checkIn, checkOut)
                .Where(d => d.Total - d.Booked - d.Held >= 1)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Held, d => d.Held + 1), cancellationToken);
            return updated == checkOut.DayNumber - checkIn.DayNumber;
        }

        public async Task ConfirmHoldAsync(
            Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken)
        {
            await LockDaysAsync(roomTypeId, checkIn, checkOut, cancellationToken);
            await Days(roomTypeId, checkIn, checkOut).ExecuteUpdateAsync(
                s => s.SetProperty(d => d.Held, d => d.Held - 1).SetProperty(d => d.Booked, d => d.Booked + 1),
                cancellationToken);
        }

        public async Task ReleaseHeldAsync(
            Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken)
        {
            await LockDaysAsync(roomTypeId, checkIn, checkOut, cancellationToken);
            await Days(roomTypeId, checkIn, checkOut)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Held, d => d.Held - 1), cancellationToken);
        }

        public async Task ReleaseBookedAsync(
            Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken)
        {
            await LockDaysAsync(roomTypeId, checkIn, checkOut, cancellationToken);
            await Days(roomTypeId, checkIn, checkOut)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Booked, d => d.Booked - 1), cancellationToken);
        }

        public async Task<bool> TrySyncTotalsAsync(
            Guid roomTypeId, DateOnly today, CancellationToken cancellationToken)
        {
            await LockDaysAsync(roomTypeId, today, DateOnly.MaxValue, cancellationToken);
            try
            {
                await _context.Database.ExecuteSqlAsync(
                    $"""
                    UPDATE "InventoryDays"
                    SET "Total" = (SELECT count(*) FROM "Rooms" WHERE "RoomTypeId" = {roomTypeId})
                    WHERE "RoomTypeId" = {roomTypeId} AND "Date" >= {today}
                    """, cancellationToken);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.CheckViolation)
            {
                return false;
            }

            return true;
        }

        private IQueryable<InventoryDay> Days(Guid roomTypeId, DateOnly from, DateOnly to) =>
            _context.InventoryDays.Where(d => d.RoomTypeId == roomTypeId && d.Date >= from && d.Date < to);

        // Row locks in date order, so overlapping stays cannot deadlock.
        private Task LockDaysAsync(Guid roomTypeId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
            _context.Database.ExecuteSqlAsync(
                $"""
                SELECT 1 FROM "InventoryDays"
                WHERE "RoomTypeId" = {roomTypeId} AND "Date" >= {from} AND "Date" < {to}
                ORDER BY "Date"
                FOR UPDATE
                """, cancellationToken);
    }
}
