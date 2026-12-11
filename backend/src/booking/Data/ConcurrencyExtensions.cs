using booking.Entities;

namespace booking.Data
{
    public static class ConcurrencyExtensions
    {
        // Forces an UPDATE of the room type on the next save. The UPDATE checks RowVersion (xmin) and bumps it,
        // so of two operations that read the same version only one can commit.
        public static void GuardRoomType(this AppDbContext context, RoomType roomType)
        {
            context.Entry(roomType).Property(rt => rt.Capacity).IsModified = true;
        }
    }
}
