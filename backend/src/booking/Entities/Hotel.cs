using booking.Common;
using booking.Entities.Enums;

namespace booking.Entities
{
    public class Hotel
    {
        public Guid Id { get; set; }
        public required string Name { get; set; }
        public required string Address { get; set; }
        public required string City { get; set; }
        public string? Description { get; set; }
        // IANA name such as "Europe/Kyiv". Decides what "today" means for this hotel's bookings and prices.
        public string TimeZoneId { get; set; } = "UTC";
        // Who added it. The limit of hotels waiting for review counts these, not memberships, so that
        // being put into a team cannot use up anyone's own limit.
        public Guid? CreatedByUserId { get; set; }
        // Only an active hotel is shown to the public and can be booked.
        public HotelStatus Status { get; set; } = HotelStatus.Active;
        public ICollection<RoomType> RoomTypes { get; set; } = new List<RoomType>();

        public Result Approve()
        {
            if (Status == HotelStatus.Active)
            {
                return Result.Failure(ErrorType.Conflict, "The hotel is already active.");
            }

            Status = HotelStatus.Active;
            return Result.Success();
        }

        // Admins approve what the public sees: a partner changing it sends the hotel back to them.
        public void ReturnToReview()
        {
            if (Status == HotelStatus.Active)
            {
                Status = HotelStatus.PendingReview;
            }
        }

        public Result Suspend()
        {
            if (Status == HotelStatus.Suspended)
            {
                return Result.Failure(ErrorType.Conflict, "The hotel is already suspended.");
            }

            Status = HotelStatus.Suspended;
            return Result.Success();
        }
    }
}
