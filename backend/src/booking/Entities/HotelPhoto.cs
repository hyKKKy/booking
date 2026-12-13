using booking.Common;
using booking.Entities.Enums;

namespace booking.Entities
{
    // The files are in storage under keys made from the two ids; this row decides who may see them.
    public class HotelPhoto
    {
        public Guid Id { get; set; }
        public Guid HotelId { get; set; }
        public Hotel Hotel { get; set; } = null!;
        public PhotoStatus Status { get; set; }
        // The order the hotel chose. The first approved photo is the cover.
        public int Position { get; set; }
        // Size of the large version.
        public int Width { get; set; }
        public int Height { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public uint RowVersion { get; set; }

        public Result Approve()
        {
            if (Status == PhotoStatus.Approved)
            {
                return Result.Failure(ErrorType.Conflict, "The photo is already approved.");
            }

            Status = PhotoStatus.Approved;
            return Result.Success();
        }

        // Also takes down a photo that was approved earlier.
        public Result Reject()
        {
            if (Status == PhotoStatus.Rejected)
            {
                return Result.Failure(ErrorType.Conflict, "The photo is already rejected.");
            }

            Status = PhotoStatus.Rejected;
            return Result.Success();
        }
    }
}
