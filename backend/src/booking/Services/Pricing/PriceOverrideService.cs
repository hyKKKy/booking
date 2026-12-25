using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Prices;
using booking.Services.Audit;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Pricing
{
    public class PriceOverrideService : IPriceOverrideService
    {
        public const int MaxDaysPerRequest = 366;

        // How far ahead prices can be set; without a bound the table could be filled indefinitely.
        public const int MaxDaysAhead = 730;

        private readonly AppDbContext _context;
        private readonly TimeProvider _timeProvider;
        private readonly IAuditLog _audit;

        public PriceOverrideService(AppDbContext context, TimeProvider timeProvider, IAuditLog audit)
        {
            _audit = audit;
            _context = context;
            _timeProvider = timeProvider;
        }

        public async Task<Result<IReadOnlyList<NightlyPriceDto>>> GetAsync(
            Guid roomTypeId, DateRangeDto range, Actor actor, CancellationToken cancellationToken)
        {
            var allowed = await CheckAsync(roomTypeId, range, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return Result<IReadOnlyList<NightlyPriceDto>>.Failure(allowed.Error!.Type, allowed.Error.Message);
            }

            var (from, to) = (range.From!.Value, range.To!.Value);
            IReadOnlyList<NightlyPriceDto> prices = await _context.PriceOverrides
                .Where(po => po.RoomTypeId == roomTypeId && po.Date >= from && po.Date < to)
                .OrderBy(po => po.Date)
                .Select(po => new NightlyPriceDto { Date = po.Date, Price = po.Price })
                .ToListAsync(cancellationToken);
            return Result<IReadOnlyList<NightlyPriceDto>>.Success(prices);
        }

        public async Task<Result> SetAsync(
            Guid roomTypeId, SetPricesDto dto, Actor actor, CancellationToken cancellationToken)
        {
            var allowed = await CheckAsync(roomTypeId, dto, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return allowed;
            }

            var today = await _context.TodayForRoomTypeAsync(_timeProvider, roomTypeId, cancellationToken);
            var past = CheckNotPast(dto.From!.Value, today);
            if (!past.IsSuccess)
            {
                return past;
            }

            if (dto.To!.Value.DayNumber - today.DayNumber > MaxDaysAhead)
            {
                return Result.Failure(
                    ErrorType.Validation, $"Prices can be set at most {MaxDaysAhead} days ahead.");
            }

            // The column has two decimals; anything finer would be rounded without telling anyone.
            if (decimal.Round(dto.Price, 2) != dto.Price)
            {
                return Result.Failure(ErrorType.Validation, "Price cannot have more than two decimal places.");
            }

            int days = dto.To!.Value.DayNumber - dto.From.Value.DayNumber;
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // One statement: all the nights change together, and two requests cannot create a duplicate.
            await _context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "PriceOverrides" ("Id", "RoomTypeId", "Date", "Price")
                SELECT gen_random_uuid(), {roomTypeId}, {dto.From.Value}::date + night, {dto.Price}
                FROM generate_series(0, {days} - 1) AS night
                ORDER BY night
                ON CONFLICT ("RoomTypeId", "Date") DO UPDATE SET "Price" = EXCLUDED."Price"
                """, cancellationToken);
            await RecordAsync(
                AuditActions.PricesSet, roomTypeId, actor, $"{dto.From.Value:yyyy-MM-dd}..{dto.To.Value:yyyy-MM-dd} = {dto.Price}",
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<Result> RemoveAsync(
            Guid roomTypeId, DateRangeDto range, Actor actor, CancellationToken cancellationToken)
        {
            var allowed = await CheckAsync(roomTypeId, range, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return allowed;
            }

            var past = CheckNotPast(
                range.From!.Value, await _context.TodayForRoomTypeAsync(_timeProvider, roomTypeId, cancellationToken));
            if (!past.IsSuccess)
            {
                return past;
            }

            var (from, to) = (range.From.Value, range.To!.Value);
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await _context.PriceOverrides
                .Where(po => po.RoomTypeId == roomTypeId && po.Date >= from && po.Date < to)
                .ExecuteDeleteAsync(cancellationToken);
            await RecordAsync(
                AuditActions.PricesRemoved, roomTypeId, actor, $"{from:yyyy-MM-dd}..{to:yyyy-MM-dd}", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        // Saved here, because nothing else saves after a price change made by a single SQL statement.
        private async Task RecordAsync(
            string action, Guid roomTypeId, Actor actor, string details, CancellationToken cancellationToken)
        {
            var hotelId = await _context.RoomTypes
                .Where(rt => rt.Id == roomTypeId)
                .Select(rt => (Guid?)rt.HotelId)
                .FirstOrDefaultAsync(cancellationToken);
            _audit.Record(actor.UserId, action, AuditTargets.RoomType, roomTypeId, hotelId, details);
            await _context.SaveChangesAsync(cancellationToken);
        }

        private async Task<Result> CheckAsync(
            Guid roomTypeId, DateRangeDto range, Actor actor, CancellationToken cancellationToken)
        {
            var hotelId = await _context.RoomTypes
                .Where(rt => rt.Id == roomTypeId)
                .Select(rt => (Guid?)rt.HotelId)
                .FirstOrDefaultAsync(cancellationToken);
            if (hotelId == null || !await _context.CanManageAsync(hotelId.Value, actor, cancellationToken))
            {
                return Result.Failure(ErrorType.NotFound, $"RoomType with ID {roomTypeId} not found.");
            }

            int days = range.To!.Value.DayNumber - range.From!.Value.DayNumber;
            if (days is < 1 or > MaxDaysPerRequest)
            {
                return Result.Failure(
                    ErrorType.Validation, $"To must be after From, at most {MaxDaysPerRequest} days later.");
            }

            return Result.Success();
        }

        private static Result CheckNotPast(DateOnly from, DateOnly today) =>
            from < today
                ? Result.Failure(ErrorType.Validation, "Prices of past nights cannot be changed.")
                : Result.Success();
    }
}
