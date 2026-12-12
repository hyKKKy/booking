using booking.Common;
using booking.Entities.Enums;

namespace booking.Entities
{
    public class Booking
    {
        // Statuses that occupy a room.
        public static readonly Status[] ActiveStatuses =
        [
            Status.Pending,
            Status.Confirmed,
            Status.CheckedIn
        ];

        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;
        public Guid RoomTypeId { get; set; }
        public RoomType RoomType { get; set; } = null!;
        public Guid? RoomId { get; set; }
        public Room? Room { get; set; }
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }
        public Status Status { get; set; } = Status.Pending;
        public decimal TotalPrice { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        // Set only while the booking is Pending: after this moment its room is released.
        public DateTimeOffset? HoldExpiresAt { get; set; }
        // Maps to the PostgreSQL xmin system column: it changes on every update of the row.
        public uint RowVersion { get; set; }

        public Result Confirm(DateTimeOffset now)
        {
            if (Status != Status.Pending)
            {
                return Refuse("Only a pending booking can be confirmed");
            }

            // The sweep may not have run yet; the deadline still counts.
            if (HoldExpiresAt <= now)
            {
                return Result.Failure(ErrorType.Conflict, "The hold of this booking has expired.");
            }

            Status = Status.Confirmed;
            HoldExpiresAt = null;
            return Result.Success();
        }

        // The money has arrived. A deadline that just passed does not matter: while the booking is
        // still pending, its room is still held.
        public Result ConfirmPaid()
        {
            if (Status != Status.Pending)
            {
                return Refuse("Only a pending booking can be confirmed");
            }

            Status = Status.Confirmed;
            HoldExpiresAt = null;
            return Result.Success();
        }

        public Result Cancel()
        {
            if (Status is not (Status.Pending or Status.Confirmed))
            {
                return Refuse("Only a pending or confirmed booking can be cancelled");
            }

            Status = Status.Cancelled;
            HoldExpiresAt = null;
            return Result.Success();
        }

        public Result Expire(DateTimeOffset now)
        {
            if (Status != Status.Pending || HoldExpiresAt is null || HoldExpiresAt > now)
            {
                return Refuse("Only a pending booking with a passed deadline can expire");
            }

            Status = Status.Expired;
            HoldExpiresAt = null;
            return Result.Success();
        }

        // Whether the room belongs to the booked type and is free is checked by the caller.
        public Result CheckInTo(Guid roomId, DateOnly today)
        {
            if (Status != Status.Confirmed)
            {
                return Refuse("Only a confirmed booking can be checked in");
            }

            if (today < CheckIn || today >= CheckOut)
            {
                return Result.Failure(ErrorType.Conflict, "Check-in is only possible during the stay.");
            }

            Status = Status.CheckedIn;
            RoomId = roomId;
            return Result.Success();
        }

        public Result CompleteStay()
        {
            if (Status != Status.CheckedIn)
            {
                return Refuse("Only a checked-in booking can be checked out");
            }

            Status = Status.CheckedOut;
            return Result.Success();
        }

        private Result Refuse(string rule) =>
            Result.Failure(ErrorType.Conflict, $"{rule} (current status: {Status}).");
    }
}
