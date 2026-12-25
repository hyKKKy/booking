using booking.Domain;
using Microsoft.EntityFrameworkCore;

namespace booking.Data
{
    // "Today" at a hotel. An unknown hotel or room type gets UTC: the caller reports the missing record itself.
    public static class HotelClock
    {
        public static async Task<DateOnly> TodayForRoomTypeAsync(
            this AppDbContext context, TimeProvider time, Guid roomTypeId, CancellationToken cancellationToken)
        {
            var zone = await context.RoomTypes
                .Where(rt => rt.Id == roomTypeId)
                .Select(rt => rt.Hotel.TimeZoneId)
                .FirstOrDefaultAsync(cancellationToken);
            return HotelTimeZone.Today(time, zone);
        }

        public static async Task<DateOnly> TodayForHotelAsync(
            this AppDbContext context, TimeProvider time, Guid hotelId, CancellationToken cancellationToken)
        {
            var zone = await context.Hotels
                .Where(h => h.Id == hotelId)
                .Select(h => h.TimeZoneId)
                .FirstOrDefaultAsync(cancellationToken);
            return HotelTimeZone.Today(time, zone);
        }
    }
}
