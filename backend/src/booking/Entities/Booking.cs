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
        // Maps to the PostgreSQL xmin system column: it changes on every update of the row.
        public uint RowVersion { get; set; }

        public Result Confirm()
        {
            if (Status != Status.Pending)
            {
                return Refuse("Only a pending booking can be confirmed");
            }

            Status = Status.Confirmed;
            return Result.Success();
        }

        public Result Cancel()
        {
            if (Status is not (Status.Pending or Status.Confirmed))
            {
                return Refuse("Only a pending or confirmed booking can be cancelled");
            }

            Status = Status.Cancelled;
            return Result.Success();
        }

        private Result Refuse(string rule) =>
            Result.Failure(ErrorType.Conflict, $"{rule} (current status: {Status}).");
    }
}
