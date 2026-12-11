using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Bookings;
using booking.Entities;
using booking.Services.Availability;
using booking.Services.Pricing;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Bookings
{
    public class BookingService : IBookingService
    {
        private const int MaxCreateAttempts = 3;

        private readonly AppDbContext _context;
        private readonly IAvailabilityService _availabilityService;
        private readonly IPricingService _pricingService;
        private readonly TimeProvider _timeProvider;

        public BookingService(
            AppDbContext context,
            IAvailabilityService availabilityService,
            IPricingService pricingService,
            TimeProvider timeProvider)
        {
            _context = context;
            _availabilityService = availabilityService;
            _pricingService = pricingService;
            _timeProvider = timeProvider;
        }

        public async Task<Result<BookingDto>> CreateAsync(
            Guid userId,
            CreateBookingDto dto,
            CancellationToken cancellationToken)
        {
            var stay = StayRules.Validate(dto.CheckIn, dto.CheckOut, StayRules.Today(_timeProvider));
            if (!stay.IsSuccess)
            {
                return Result<BookingDto>.Failure(stay.Error!.Type, stay.Error.Message);
            }

            for (var attempt = 1; attempt <= MaxCreateAttempts; attempt++)
            {
                // A failed attempt leaves a stale room type and an unsaved booking in the tracker.
                _context.ChangeTracker.Clear();

                try
                {
                    return await TryCreateAsync(userId, dto, cancellationToken);
                }
                catch (DbUpdateConcurrencyException) when (attempt < MaxCreateAttempts)
                {
                    // Random pause so that competing requests do not collide again in lockstep.
                    await Task.Delay(Random.Shared.Next(10, 50), cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    break;
                }
            }

            return Result<BookingDto>.Failure(ErrorType.Conflict, "This room type is being booked right now. Please try again.");
        }

        private async Task<Result<BookingDto>> TryCreateAsync(
            Guid userId,
            CreateBookingDto dto,
            CancellationToken cancellationToken)
        {
            // Order matters: RowVersion must be read BEFORE availability is counted. A booking committed
            // after this line changes the version, so our save fails instead of overbooking.
            var roomType = await _context.RoomTypes
                .FirstOrDefaultAsync(rt => rt.Id == dto.RoomTypeId, cancellationToken);
            if (roomType == null)
            {
                return Result<BookingDto>.Failure(ErrorType.NotFound, $"RoomType with ID {dto.RoomTypeId} not found.");
            }

            var available = await _availabilityService
                .GetAvailableCountAsync(dto.RoomTypeId, dto.CheckIn, dto.CheckOut, cancellationToken);
            if (!available.IsSuccess)
            {
                return Result<BookingDto>.Failure(available.Error!.Type, available.Error.Message);
            }

            if (available.Value == 0)
            {
                return Result<BookingDto>.Failure(ErrorType.Conflict, "No rooms of this type are available for these dates.");
            }

            var price = await _pricingService
                .CalculateTotalAsync(dto.RoomTypeId, dto.CheckIn, dto.CheckOut, cancellationToken);
            if (!price.IsSuccess)
            {
                return Result<BookingDto>.Failure(price.Error!.Type, price.Error.Message);
            }

            var newBooking = new Booking
            {
                UserId = userId,
                RoomTypeId = dto.RoomTypeId,
                CheckIn = dto.CheckIn,
                CheckOut = dto.CheckOut,
                TotalPrice = price.Value,
                CreatedAt = _timeProvider.GetUtcNow()
            };
            _context.Bookings.Add(newBooking);
            _context.GuardRoomType(roomType);

            // One SaveChanges is one transaction: the insert is rolled back if the version check fails.
            await _context.SaveChangesAsync(cancellationToken);

            return Result<BookingDto>.Success(ToDto(newBooking));
        }

        public async Task<PagedResult<BookingDto>> GetForUserAsync(Guid userId, PageQuery paging, CancellationToken cancellationToken)
        {
            return await _context.Bookings
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.CreatedAt)
                .ThenBy(b => b.Id)
                .Select(b => new BookingDto
                {
                    Id = b.Id,
                    RoomTypeId = b.RoomTypeId,
                    CheckIn = b.CheckIn,
                    CheckOut = b.CheckOut,
                    Status = b.Status,
                    TotalPrice = b.TotalPrice,
                    CreatedAt = b.CreatedAt
                })
                .ToPagedAsync(paging, cancellationToken);
        }

        public async Task<Result<BookingDto>> GetByIdAsync(
            Guid id,
            Guid userId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            var found = await FindVisibleAsync(id, userId, isAdmin, cancellationToken);
            if (found == null)
            {
                return Result<BookingDto>.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            return Result<BookingDto>.Success(ToDto(found));
        }

        public async Task<Result> CancelAsync(
            Guid id,
            Guid userId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            var found = await FindVisibleAsync(id, userId, isAdmin, cancellationToken);
            if (found == null)
            {
                return Result.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            var cancelled = found.Cancel();
            if (!cancelled.IsSuccess)
            {
                return cancelled;
            }

            return await SaveStatusChangeAsync(cancellationToken);
        }

        public async Task<Result> ConfirmAsync(Guid id, CancellationToken cancellationToken)
        {
            var found = await _context.Bookings.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
            if (found == null)
            {
                return Result.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            var confirmed = found.Confirm();
            if (!confirmed.IsSuccess)
            {
                return confirmed;
            }

            return await SaveStatusChangeAsync(cancellationToken);
        }

        public async Task<Result> PrepareRoomRemovalFromTypeAsync(Room room, CancellationToken cancellationToken)
        {
            var today = StayRules.Today(_timeProvider);

            bool isAssigned = await _context.Bookings.AnyAsync(
                b => b.RoomId == room.Id && Booking.ActiveStatuses.Contains(b.Status) && b.CheckOut > today,
                cancellationToken);
            if (isAssigned)
            {
                return Result.Failure(ErrorType.Conflict, "The room is assigned to an active booking.");
            }

            // Bookings reference the type, not a room, so the type must still cover them without this room.
            var stays = await _context.Bookings
                .Where(b => b.RoomTypeId == room.RoomTypeId
                    && Booking.ActiveStatuses.Contains(b.Status)
                    && b.CheckOut > today)
                .Select(b => new Stay(b.CheckIn, b.CheckOut))
                .ToListAsync(cancellationToken);

            if (stays.Count > 0)
            {
                int remainingRooms = await _context.Rooms
                    .CountAsync(r => r.RoomTypeId == room.RoomTypeId && r.Id != room.Id, cancellationToken);
                int peak = AvailabilityCalculator.PeakOccupancy(stays, today, stays.Max(s => s.CheckOut));
                if (peak > remainingRooms)
                {
                    return Result.Failure(ErrorType.Conflict, "Active bookings of this room type still need this room.");
                }
            }

            // room.RoomType was loaded before the queries above, so its RowVersion predates them.
            _context.GuardRoomType(room.RoomType);
            return Result.Success();
        }

        // Someone else's booking is reported as missing, so its existence is not revealed.
        private Task<Booking?> FindVisibleAsync(Guid id, Guid userId, bool isAdmin, CancellationToken cancellationToken)
        {
            return _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id && (isAdmin || b.UserId == userId), cancellationToken);
        }

        private async Task<Result> SaveStatusChangeAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Not retried: the caller decided based on a status that is no longer true.
                return Result.Failure(ErrorType.Conflict, "The booking was changed by another request. Reload it and try again.");
            }

            return Result.Success();
        }

        private static string BookingNotFound(Guid id) => $"Booking with ID {id} not found.";

        private static BookingDto ToDto(Booking source)
        {
            return new BookingDto
            {
                Id = source.Id,
                RoomTypeId = source.RoomTypeId,
                CheckIn = source.CheckIn,
                CheckOut = source.CheckOut,
                Status = source.Status,
                TotalPrice = source.TotalPrice,
                CreatedAt = source.CreatedAt
            };
        }
    }
}
