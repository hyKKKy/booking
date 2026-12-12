using booking.Common;
using booking.Entities;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace booking.Data
{
    // The one place that decides which hotels a caller may manage. Callers who may not are
    // answered as if the thing did not exist, so ids cannot be probed.
    public static class PropertyAccessExtensions
    {
        public static async Task<bool> CanManageAsync(
            this AppDbContext context, Guid hotelId, Actor actor, CancellationToken cancellationToken) =>
            actor.IsAdmin || await context.HotelMembers
                .AnyAsync(m => m.HotelId == hotelId && m.UserId == actor.UserId, cancellationToken);

        public static IQueryable<Hotel> ManagedBy(this IQueryable<Hotel> hotels, AppDbContext context, Actor actor) =>
            actor.IsAdmin
                ? hotels
                : hotels.Where(h => context.HotelMembers.Any(m => m.HotelId == h.Id && m.UserId == actor.UserId));

        public static IQueryable<Room> ManagedBy(this IQueryable<Room> rooms, AppDbContext context, Actor actor) =>
            actor.IsAdmin
                ? rooms
                : rooms.Where(r => context.HotelMembers.Any(
                    m => m.HotelId == r.RoomType.HotelId && m.UserId == actor.UserId));

        // What a caller may read in the public catalog: active hotels, plus their own.
        public static IQueryable<RoomType> VisibleTo(
            this IQueryable<RoomType> roomTypes, AppDbContext context, Actor? actor)
        {
            if (actor is { IsAdmin: true })
            {
                return roomTypes;
            }

            var userId = actor?.UserId;
            return roomTypes.Where(rt => rt.Hotel.Status == HotelStatus.Active
                || context.HotelMembers.Any(m => m.HotelId == rt.HotelId && m.UserId == userId));
        }
    }
}
