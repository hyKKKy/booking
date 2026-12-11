using booking.Common;
using booking.Data;
using booking.Domain;
using booking.Entities;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Availability
{
    public class AvailabilityService : IAvailabilityService
    {
        private readonly AppDbContext _context;

        public AvailabilityService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Result<int>> GetAvailableCountAsync(
            Guid roomTypeId,
            DateOnly checkIn,
            DateOnly checkOut,
            CancellationToken cancellationToken)
        {
            if (checkOut <= checkIn)
            {
                return Result<int>.Failure(ErrorType.Validation, "Check-out must be after check-in.");
            }

            int? roomCount = await _context.RoomTypes
                .Where(rt => rt.Id == roomTypeId)
                .Select(rt => (int?)rt.Rooms.Count)
                .FirstOrDefaultAsync(cancellationToken);
            if (roomCount == null)
            {
                return Result<int>.Failure(ErrorType.NotFound, $"RoomType with ID {roomTypeId} not found.");
            }

            var stays = await _context.Bookings
                .Where(b => b.RoomTypeId == roomTypeId
                    && Booking.ActiveStatuses.Contains(b.Status)
                    && b.CheckIn < checkOut && b.CheckOut > checkIn)
                .Select(b => new Stay(b.CheckIn, b.CheckOut))
                .ToListAsync(cancellationToken);

            return Result<int>.Success(
                AvailabilityCalculator.AvailableRooms(roomCount.Value, stays, checkIn, checkOut));
        }
    }
}
