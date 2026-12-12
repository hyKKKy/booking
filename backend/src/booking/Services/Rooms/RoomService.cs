using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Rooms;
using booking.Entities;
using booking.Entities.Enums;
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

        public RoomService(AppDbContext context, IInventoryService inventory, TimeProvider timeProvider)
        {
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
            await _inventory.LockRoomTypeForRoomChangeAsync(roomType.Id, cancellationToken);

            bool roomExists = await _context.Rooms
                .AnyAsync(r => r.Number == dto.Number && r.RoomType.HotelId == roomType.HotelId, cancellationToken);
            if (roomExists)
            {
                return Result<RoomDto>.Failure(ErrorType.Conflict, DuplicateNumber(dto.Number));
            }

            var room = new Room { Number = dto.Number, RoomTypeId = dto.RoomTypeId };
            _context.Rooms.Add(room);
            await _context.SaveChangesAsync(cancellationToken);
            // Adding a room only raises the totals, so a failure means the counters are already wrong.
            // The failed statement aborts the transaction: reporting success would report a lost room.
            if (!await _inventory.TrySyncTotalsAsync(roomType.Id, StayRules.Today(_timeProvider), cancellationToken))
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

            var today = StayRules.Today(_timeProvider);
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
