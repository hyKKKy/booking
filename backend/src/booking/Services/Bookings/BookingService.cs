using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Bookings;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Audit;
using booking.Services.Inventory;
using booking.Services.Pricing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace booking.Services.Bookings
{
    public class BookingService : IBookingService
    {
        // One sweep handles this many holds; the rest wait for the next one.
        private const int ExpiryBatchSize = 100;

        private readonly AppDbContext _context;
        private readonly IInventoryService _inventory;
        private readonly IAuditLog _audit;
        private readonly IPricingService _pricingService;
        private readonly TimeProvider _timeProvider;
        private readonly BookingOptions _options;
        private readonly ILogger<BookingService> _logger;

        public BookingService(
            AppDbContext context,
            IInventoryService inventory,
            IAuditLog audit,
            IPricingService pricingService,
            TimeProvider timeProvider,
            IOptions<BookingOptions> options,
            ILogger<BookingService> logger)
        {
            _context = context;
            _inventory = inventory;
            _audit = audit;
            _pricingService = pricingService;
            _timeProvider = timeProvider;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<Result<BookingDto>> CreateAsync(
            Guid userId,
            CreateBookingDto dto,
            CancellationToken cancellationToken)
        {
            var today = await _context.TodayForRoomTypeAsync(_timeProvider, dto.RoomTypeId, cancellationToken);
            var stay = StayRules.Validate(dto.CheckIn, dto.CheckOut, today);
            if (!stay.IsSuccess)
            {
                return Result<BookingDto>.Failure(stay.Error!.Type, stay.Error.Message);
            }

            // A hotel that is not active is reported like a missing one.
            if (!await IsBookableAsync(dto.RoomTypeId, cancellationToken))
            {
                return Result<BookingDto>.Failure(ErrorType.NotFound, $"RoomType with ID {dto.RoomTypeId} not found.");
            }

            await _inventory.EnsureDaysAsync(dto.RoomTypeId, dto.CheckIn, dto.CheckOut, cancellationToken);

            // The counters and the booking are committed together, or not at all.
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await _inventory.LockRoomTypeForBookingAsync(dto.RoomTypeId, cancellationToken);

            // Checked again under a lock on the hotel: a suspension that is being saved right now
            // is waited for, and then no booking is made.
            await _context.Database.ExecuteSqlAsync(
                $"""
                SELECT 1 FROM "Hotels" h JOIN "RoomTypes" rt ON rt."HotelId" = h."Id"
                WHERE rt."Id" = {dto.RoomTypeId} FOR SHARE OF h
                """, cancellationToken);
            if (!await IsBookableAsync(dto.RoomTypeId, cancellationToken))
            {
                return Result<BookingDto>.Failure(ErrorType.NotFound, $"RoomType with ID {dto.RoomTypeId} not found.");
            }

            if (!await _inventory.TryHoldAsync(dto.RoomTypeId, dto.CheckIn, dto.CheckOut, cancellationToken))
            {
                return Result<BookingDto>.Failure(ErrorType.Conflict, "No rooms of this type are available for these dates.");
            }

            var price = await _pricingService
                .CalculateTotalAsync(dto.RoomTypeId, dto.CheckIn, dto.CheckOut, cancellationToken);
            if (!price.IsSuccess)
            {
                return Result<BookingDto>.Failure(price.Error!.Type, price.Error.Message);
            }

            if (dto.ExpectedTotal is { } expected && expected != price.Value)
            {
                // Returning without a commit releases the room taken above.
                return Result<BookingDto>.Failure(
                    ErrorType.Conflict,
                    "The price has changed. Check the new total and book again.",
                    new Dictionary<string, object?> { ["code"] = "booking.price_changed", ["currentTotal"] = price.Value });
            }

            var now = _timeProvider.GetUtcNow();
            var newBooking = new Booking
            {
                UserId = userId,
                RoomTypeId = dto.RoomTypeId,
                CheckIn = dto.CheckIn,
                CheckOut = dto.CheckOut,
                TotalPrice = price.Value,
                CreatedAt = now,
                HoldExpiresAt = now.AddMinutes(_options.HoldMinutes)
            };
            _context.Bookings.Add(newBooking);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<BookingDto>.Success(ToDto(newBooking));
        }

        private Task<bool> IsBookableAsync(Guid roomTypeId, CancellationToken cancellationToken) =>
            _context.RoomTypes.AnyAsync(
                rt => rt.Id == roomTypeId && rt.Hotel.Status == HotelStatus.Active, cancellationToken);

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
                    RoomId = b.RoomId,
                    CheckIn = b.CheckIn,
                    CheckOut = b.CheckOut,
                    Status = b.Status,
                    TotalPrice = b.TotalPrice,
                    CreatedAt = b.CreatedAt,
                    HoldExpiresAt = b.HoldExpiresAt
                })
                .ToPagedAsync(paging, cancellationToken);
        }

        public async Task<Result<BookingDto>> GetByIdAsync(Guid id, Actor actor, CancellationToken cancellationToken)
        {
            var found = await FindVisibleAsync(id, actor, cancellationToken);
            if (found == null)
            {
                return Result<BookingDto>.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            return Result<BookingDto>.Success(ToDto(found));
        }

        public async Task<Result> CancelAsync(Guid id, Actor actor, CancellationToken cancellationToken)
        {
            var found = await FindVisibleAsync(id, actor, cancellationToken);
            if (found == null)
            {
                return Result.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            bool wasPending = found.Status == Status.Pending;
            // A cancellation refunds in full, so once the stay has begun a guest cannot take back a
            // night they may already have used. The hotel still can.
            if (found.Status == Status.Confirmed
                && found.CheckIn <= await _context.TodayForRoomTypeAsync(_timeProvider, found.RoomTypeId, cancellationToken)
                && await FindManagedAsync(id, actor, cancellationToken) == null)
            {
                return Result.Failure(
                    ErrorType.Conflict, "The stay has already started. Contact the hotel to cancel.");
            }

            var before = found.Status;
            var cancelled = found.Cancel();
            if (!cancelled.IsSuccess)
            {
                return cancelled;
            }

            await RecordAsync(found, actor, AuditActions.BookingCancelled, before, cancellationToken);

            return await SaveStatusChangeAsync(
                async () =>
                {
                    await (wasPending
                        ? _inventory.ReleaseHeldAsync(found.RoomTypeId, found.CheckIn, found.CheckOut, cancellationToken)
                        : _inventory.ReleaseBookedAsync(found.RoomTypeId, found.CheckIn, found.CheckOut, cancellationToken));
                    // Recorded with the cancellation itself, so a paid booking is never left unrefunded.
                    await _context.Payments
                        .Where(p => p.BookingId == id && p.Status == PaymentStatus.Succeeded)
                        .ExecuteUpdateAsync(
                            set => set.SetProperty(p => p.Status, PaymentStatus.RefundPending), cancellationToken);
                },
                cancellationToken);
        }

        public async Task<Result> ConfirmAsync(Guid id, Actor actor, CancellationToken cancellationToken)
        {
            var found = await FindManagedAsync(id, actor, cancellationToken);
            if (found == null)
            {
                return Result.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            // Payment confirms bookings. By hand only an admin may, for money received another way.
            if (!actor.IsAdmin)
            {
                return Result.Failure(ErrorType.Forbidden, "A booking is confirmed by its payment.");
            }

            var before = found.Status;
            var confirmed = found.Confirm(_timeProvider.GetUtcNow());
            if (!confirmed.IsSuccess)
            {
                return confirmed;
            }

            await RecordAsync(found, actor, AuditActions.BookingConfirmed, before, cancellationToken);

            return await SaveStatusChangeAsync(
                () => _inventory.ConfirmHoldAsync(found.RoomTypeId, found.CheckIn, found.CheckOut, cancellationToken),
                cancellationToken);
        }

        public async Task<Result> CheckInAsync(Guid id, Guid roomId, Actor actor, CancellationToken cancellationToken)
        {
            var found = await FindManagedAsync(id, actor, cancellationToken);
            if (found == null)
            {
                return Result.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // The room cannot be moved to another type while this transaction is open.
            await _inventory.LockRoomTypeForBookingAsync(found.RoomTypeId, cancellationToken);

            // One answer for "no such room" and "not of this type", so other hotels' ids cannot be probed.
            bool fits = await _context.Rooms
                .AnyAsync(r => r.Id == roomId && r.RoomTypeId == found.RoomTypeId, cancellationToken);
            if (!fits)
            {
                return Result.Failure(ErrorType.NotFound, $"The booked room type has no room with ID {roomId}.");
            }

            var before = found.Status;
            var checkedIn = found.CheckInTo(
                roomId, await _context.TodayForRoomTypeAsync(_timeProvider, found.RoomTypeId, cancellationToken));
            if (!checkedIn.IsSuccess)
            {
                return checkedIn;
            }

            await RecordAsync(found, actor, AuditActions.BookingCheckedIn, before, cancellationToken);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ChangedByAnotherRequest();
            }
            catch (DbUpdateException exception) when (exception.IsUniqueViolation())
            {
                // The unique index allows one checked-in booking per room.
                return Result.Failure(ErrorType.Conflict, "The room is occupied.");
            }

            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<Result> CheckOutAsync(Guid id, Actor actor, CancellationToken cancellationToken)
        {
            var found = await FindManagedAsync(id, actor, cancellationToken);
            if (found == null)
            {
                return Result.Failure(ErrorType.NotFound, BookingNotFound(id));
            }

            var before = found.Status;
            var completed = found.CompleteStay();
            if (!completed.IsSuccess)
            {
                return completed;
            }

            await RecordAsync(found, actor, AuditActions.BookingCheckedOut, before, cancellationToken);

            // Leaving early frees the nights that were not used, starting with tonight.
            var today = await _context.TodayForRoomTypeAsync(_timeProvider, found.RoomTypeId, cancellationToken);
            var freeFrom = today > found.CheckIn ? today : found.CheckIn;
            return await SaveStatusChangeAsync(
                () => freeFrom < found.CheckOut
                    ? _inventory.ReleaseBookedAsync(found.RoomTypeId, freeFrom, found.CheckOut, cancellationToken)
                    : Task.CompletedTask,
                cancellationToken);
        }

        public async Task<int> ExpireHoldsAsync(CancellationToken cancellationToken)
        {
            var now = _timeProvider.GetUtcNow();
            var due = await _context.Bookings
                .Where(b => b.Status == Status.Pending && b.HoldExpiresAt <= now)
                .OrderBy(b => b.HoldExpiresAt)
                .Select(b => b.Id)
                .Take(ExpiryBatchSize)
                .ToListAsync(cancellationToken);

            int expired = 0;
            foreach (var id in due)
            {
                try
                {
                    if (await TryExpireAsync(id, now, cancellationToken))
                    {
                        expired++;
                    }
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // One broken booking must not keep every later one from expiring.
                    _logger.LogError(exception, "Booking {BookingId} could not be expired.", id);
                }
            }

            return expired;
        }

        // Each booking in its own transaction, so one failure does not undo the others.
        private async Task<bool> TryExpireAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
        {
            _context.ChangeTracker.Clear();
            var found = await _context.Bookings.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
            if (found == null || !found.Expire(now).IsSuccess)
            {
                return false;
            }

            var saved = await SaveStatusChangeAsync(
                () => _inventory.ReleaseHeldAsync(found.RoomTypeId, found.CheckIn, found.CheckOut, cancellationToken),
                cancellationToken);
            return saved.IsSuccess;
        }

        public async Task<Result<PagedResult<HotelBookingDto>>> GetForHotelAsync(
            Guid hotelId, Status? status, Actor actor, PageQuery paging, CancellationToken cancellationToken)
        {
            bool canManage = await _context.Hotels.AnyAsync(h => h.Id == hotelId, cancellationToken)
                && await _context.CanManageAsync(hotelId, actor, cancellationToken);
            if (!canManage)
            {
                return Result<PagedResult<HotelBookingDto>>.Failure(ErrorType.NotFound, $"Hotel with ID {hotelId} not found.");
            }

            var query = _context.Bookings.Where(b => b.RoomType.HotelId == hotelId);
            if (status.HasValue)
            {
                query = query.Where(b => b.Status == status.Value);
            }

            var page = await query
                .OrderByDescending(b => b.CheckIn)
                .ThenBy(b => b.Id)
                .Select(b => new HotelBookingDto
                {
                    Id = b.Id,
                    RoomTypeId = b.RoomTypeId,
                    RoomId = b.RoomId,
                    CheckIn = b.CheckIn,
                    CheckOut = b.CheckOut,
                    Status = b.Status,
                    TotalPrice = b.TotalPrice,
                    CreatedAt = b.CreatedAt,
                    HoldExpiresAt = b.HoldExpiresAt,
                    GuestName = Booking.ActiveStatuses.Contains(b.Status) ? b.User.Name : null,
                    GuestEmail = Booking.ActiveStatuses.Contains(b.Status) ? b.User.Email : null
                })
                .ToPagedAsync(paging, cancellationToken);

            return Result<PagedResult<HotelBookingDto>>.Success(page);
        }

        // A booking the caller may see and cancel: their own, or one of a hotel they manage.
        // Any other is reported as missing, so its existence is not revealed.
        private Task<Booking?> FindVisibleAsync(Guid id, Actor actor, CancellationToken cancellationToken) =>
            _context.Bookings.FirstOrDefaultAsync(
                b => b.Id == id && (actor.IsAdmin
                    || b.UserId == actor.UserId
                    || _context.HotelMembers.Any(m => m.HotelId == b.RoomType.HotelId && m.UserId == actor.UserId)),
                cancellationToken);

        // A booking the caller may act on as the hotel. Being its guest is not enough.
        private Task<Booking?> FindManagedAsync(Guid id, Actor actor, CancellationToken cancellationToken) =>
            _context.Bookings.FirstOrDefaultAsync(
                b => b.Id == id && (actor.IsAdmin
                    || _context.HotelMembers.Any(m => m.HotelId == b.RoomType.HotelId && m.UserId == actor.UserId)),
                cancellationToken);

        // Saves the new status and what follows from it (counters, refunds) in one transaction. The booking is saved first:
        // its row version decides which of two competing changes may touch the counters.
        private async Task<Result> SaveStatusChangeAsync(Func<Task> alongWithIt, CancellationToken cancellationToken)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Not retried: the caller decided based on a status that is no longer true.
                return ChangedByAnotherRequest();
            }

            await alongWithIt();
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        // Added to the unit of work: it is saved together with the new status, or not at all.
        private async Task RecordAsync(
            Booking booking, Actor actor, string action, Status before, CancellationToken cancellationToken)
        {
            var hotelId = await _context.RoomTypes
                .Where(rt => rt.Id == booking.RoomTypeId)
                .Select(rt => (Guid?)rt.HotelId)
                .FirstOrDefaultAsync(cancellationToken);
            _audit.Record(actor.UserId, action, AuditTargets.Booking, booking.Id, hotelId, $"{before} -> {booking.Status}");
        }

        private static Result ChangedByAnotherRequest() =>
            Result.Failure(ErrorType.Conflict, "The booking was changed by another request. Reload it and try again.");

        private static string BookingNotFound(Guid id) => $"Booking with ID {id} not found.";

        private static BookingDto ToDto(Booking source)
        {
            return new BookingDto
            {
                Id = source.Id,
                RoomTypeId = source.RoomTypeId,
                RoomId = source.RoomId,
                CheckIn = source.CheckIn,
                CheckOut = source.CheckOut,
                Status = source.Status,
                TotalPrice = source.TotalPrice,
                CreatedAt = source.CreatedAt,
                HoldExpiresAt = source.HoldExpiresAt
            };
        }
    }
}
