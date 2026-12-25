using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Rooms;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Audit;
using booking.Services.Inventory;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Rooms
{
    public class RoomService : IRoomService
    {
        private const string InconsistentInventory = "The availability of this room type is inconsistent.";

        private readonly AppDbContext _context;
        private readonly IInventoryService _inventory;
        private readonly TimeProvider _timeProvider;
        private readonly IAuditLog _audit;

        public RoomService(AppDbContext context, IInventoryService inventory, TimeProvider timeProvider, IAuditLog audit)
        {
            _audit = audit;
            _context = context;
            _inventory = inventory;
            _timeProvider = timeProvider;
        }

        public async Task<Result<RoomDto>> CreateAsync(CreateRoomDto dto, Actor actor, CancellationToken cancellationToken)
        {
            var roomType = await _context.RoomTypes
                .FirstOrDefaultAsync(rt => rt.Id == dto.RoomTypeId, cancellationToken);
            if (roomType == null || !await _context.CanManageAsync(roomType.HotelId, actor, cancellationToken))
            {
                return Result<RoomDto>.Failure(ErrorType.NotFound, $"RoomType with ID {dto.RoomTypeId} not found.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // The hotel first, then the room type, in this order everywhere, so the count below cannot be passed
            // by parallel requests.
            await _context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Hotels" WHERE "Id" = {roomType.HotelId} FOR NO KEY UPDATE""", cancellationToken);
            await _inventory.LockRoomTypeForRoomChangeAsync(roomType.Id, cancellationToken);

            if (await _context.Rooms.CountAsync(r => r.RoomType.HotelId == roomType.HotelId, cancellationToken)
                >= RoomLimits.PerHotelMax)
            {
                return Result<RoomDto>.Failure(
                    ErrorType.Conflict, $"A hotel can have at most {RoomLimits.PerHotelMax} rooms.");
            }

            bool roomExists = await _context.Rooms
                .AnyAsync(r => r.Number == dto.Number && r.RoomType.HotelId == roomType.HotelId, cancellationToken);
            if (roomExists)
            {
                return Result<RoomDto>.Failure(ErrorType.Conflict, DuplicateNumber(dto.Number));
            }

            var room = new Room { Number = dto.Number, RoomTypeId = dto.RoomTypeId };
            _context.Rooms.Add(room);
            _audit.Record(actor.UserId, AuditActions.RoomCreated, AuditTargets.Room, room.Id, roomType.HotelId);
            await _context.SaveChangesAsync(cancellationToken);
            // Adding a room only raises the totals, so a failure means the counters are already wrong.
            // The failed statement aborts the transaction: reporting success would report a lost room.
            if (!await _inventory.TrySyncTotalsAsync(
                roomType.Id, await _context.TodayForHotelAsync(_timeProvider, roomType.HotelId, cancellationToken), cancellationToken))
            {
                return Result<RoomDto>.Failure(ErrorType.Conflict, InconsistentInventory);
            }

            await transaction.CommitAsync(cancellationToken);

            return Result<RoomDto>.Success(new RoomDto { Id = room.Id, Number = room.Number, RoomTypeId = room.RoomTypeId });
        }

        public async Task<Result> UpdateAsync(Guid id, UpdateRoomDto dto, Actor actor, CancellationToken cancellationToken)
        {
            var room = await _context.Rooms
                .Include(r => r.RoomType)
                .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (room == null || !await _context.CanManageAsync(room.RoomType.HotelId, actor, cancellationToken))
            {
                return Result.Failure(ErrorType.NotFound, $"Room with ID {id} not found.");
            }

            var target = await _context.RoomTypes
                .FirstOrDefaultAsync(rt => rt.Id == dto.RoomTypeId, cancellationToken);
            // Another hotel's type is "not found" unless the caller manages that hotel too.
            if (target == null || !await _context.CanManageAsync(target.HotelId, actor, cancellationToken))
            {
                return Result.Failure(ErrorType.NotFound, $"RoomType with ID {dto.RoomTypeId} not found.");
            }

            if (target.HotelId != room.RoomType.HotelId)
            {
                return Result.Failure(ErrorType.Validation, "Room type belongs to a different hotel.");
            }

            var sourceTypeId = room.RoomTypeId;
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // Always in id order, so two opposite moves cannot deadlock.
            foreach (var typeId in new[] { sourceTypeId, target.Id }.Distinct().Order())
            {
                await _inventory.LockRoomTypeForRoomChangeAsync(typeId, cancellationToken);
            }

            // Read again under the lock: another request may have moved the room meanwhile.
            await _context.Entry(room).ReloadAsync(cancellationToken);
            if (room.RoomTypeId != sourceTypeId)
            {
                return Result.Failure(ErrorType.Conflict, "The room was changed by another request. Please try again.");
            }

            bool roomExists = await _context.Rooms.AnyAsync(
                r => r.Id != id && r.Number == dto.Number && r.RoomType.HotelId == target.HotelId, cancellationToken);
            if (roomExists)
            {
                return Result.Failure(ErrorType.Conflict, DuplicateNumber(dto.Number));
            }

            var today = await _context.TodayForHotelAsync(_timeProvider, target.HotelId, cancellationToken);
            bool moves = target.Id != sourceTypeId;
            if (moves)
            {
                // A checked-in guest is in the room even after the planned check-out day.
                bool isAssigned = await _context.Bookings.AnyAsync(
                    b => b.RoomId == id
                        && (b.Status == Status.CheckedIn
                            || (Booking.ActiveStatuses.Contains(b.Status) && b.CheckOut > today)),
                    cancellationToken);
                if (isAssigned)
                {
                    return Result.Failure(ErrorType.Conflict, "The room is assigned to an active booking.");
                }
            }

            room.Number = dto.Number;
            room.RoomTypeId = target.Id;
            _audit.Record(
                actor.UserId, AuditActions.RoomUpdated, AuditTargets.Room, room.Id, target.HotelId, moves ? "type changed" : null);
            await _context.SaveChangesAsync(cancellationToken);

            if (moves)
            {
                // Bookings reference the type, not a room, so the type must still cover them without it.
                if (!await _inventory.TrySyncTotalsAsync(sourceTypeId, today, cancellationToken))
                {
                    return Result.Failure(ErrorType.Conflict, "Active bookings of this room type still need this room.");
                }

                if (!await _inventory.TrySyncTotalsAsync(target.Id, today, cancellationToken))
                {
                    return Result.Failure(ErrorType.Conflict, InconsistentInventory);
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        private static string DuplicateNumber(string number) =>
            $"A room with the number '{number}' already exists in this hotel.";
    }
}
