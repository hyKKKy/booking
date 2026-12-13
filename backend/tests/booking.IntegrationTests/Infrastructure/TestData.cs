using booking.Entities;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests.Infrastructure
{
    public sealed record RoomTypeSeed(Guid HotelId, Guid Id, IReadOnlyList<Guid> RoomIds);

    // Builds the data a test needs directly in the database, bypassing the API.
    public sealed class TestData(ApiFixture fixture)
    {
        public async Task<User> AddUserAsync(Role role = Role.RegularUser, bool confirmed = true)
        {
            var email = $"{Guid.NewGuid():N}@example.test";
            var user = new User
            {
                Name = "Test User",
                Email = email,
                UserName = email,
                NormalizedEmail = email.ToUpperInvariant(),
                NormalizedUserName = email.ToUpperInvariant(),
                SecurityStamp = Guid.NewGuid().ToString(),
                PasswordHash = "not-a-real-hash",
                Role = role,
                EmailConfirmed = confirmed
            };
            await fixture.WithDbAsync(async context =>
            {
                context.Users.Add(user);
                await context.SaveChangesAsync();
            });
            return user;
        }

        public Task<User> AddAdminAsync() => AddUserAsync(Role.Admin);

        public async Task<Guid> AddHotelAsync()
        {
            var hotel = new Hotel { Name = "Test Hotel", Address = "Main street 1", City = "Lviv" };
            await fixture.WithDbAsync(async context =>
            {
                context.Hotels.Add(hotel);
                await context.SaveChangesAsync();
            });
            return hotel.Id;
        }

        public Task AddMemberAsync(Guid hotelId, User user, MemberRole role = MemberRole.Owner) =>
            fixture.WithDbAsync(async context =>
            {
                context.HotelMembers.Add(new HotelMember { HotelId = hotelId, UserId = user.Id, Role = role });
                await context.SaveChangesAsync();
            });

        public async Task<RoomTypeSeed> AddRoomTypeAsync(int rooms = 1, decimal basePrice = 100m, Guid? hotelId = null)
        {
            var hotel = hotelId ?? await AddHotelAsync();
            var roomType = new RoomType
            {
                Name = $"Type {Guid.NewGuid():N}"[..20],
                Capacity = 2,
                BasePrice = basePrice,
                HotelId = hotel
            };
            for (var i = 0; i < rooms; i++)
            {
                roomType.Rooms.Add(new Room { Number = $"{i + 1}" });
            }

            await fixture.WithDbAsync(async context =>
            {
                context.RoomTypes.Add(roomType);
                await context.SaveChangesAsync();
            });
            return new RoomTypeSeed(hotel, roomType.Id, roomType.Rooms.Select(r => r.Id).ToList());
        }

        public Task AddPriceOverrideAsync(Guid roomTypeId, DateOnly date, decimal price) =>
            fixture.WithDbAsync(async context =>
            {
                context.PriceOverrides.Add(new PriceOverride { RoomTypeId = roomTypeId, Date = date, Price = price });
                await context.SaveChangesAsync();
            });

        public async Task<Booking> AddBookingAsync(
            User user,
            Guid roomTypeId,
            DateOnly checkIn,
            DateOnly checkOut,
            Status status = Status.Pending,
            Guid? roomId = null)
        {
            var booking = new Booking
            {
                UserId = user.Id,
                RoomTypeId = roomTypeId,
                RoomId = roomId,
                CheckIn = checkIn,
                CheckOut = checkOut,
                Status = status,
                TotalPrice = 100m,
                CreatedAt = fixture.Time.GetUtcNow(),
                HoldExpiresAt = status == Status.Pending ? fixture.Time.GetUtcNow().AddDays(1) : null
            };
            var held = status == Status.Pending ? 1 : 0;
            var booked = status is Status.Confirmed or Status.CheckedIn ? 1 : 0;
            await fixture.WithDbAsync(async context =>
            {
                context.Bookings.Add(booking);
                await context.SaveChangesAsync();

                // The counters the application would have written for this booking.
                for (var night = checkIn; night < checkOut && held + booked > 0; night = night.AddDays(1))
                {
                    await context.Database.ExecuteSqlAsync(
                        $"""
                        INSERT INTO "InventoryDays" ("RoomTypeId", "Date", "Total", "Booked", "Held")
                        SELECT {roomTypeId}, {night}, count(*), {booked}, {held} FROM "Rooms" WHERE "RoomTypeId" = {roomTypeId}
                        ON CONFLICT ("RoomTypeId", "Date") DO UPDATE
                        SET "Booked" = "InventoryDays"."Booked" + {booked}, "Held" = "InventoryDays"."Held" + {held}
                        """);
                }
            });
            return booking;
        }
    }
}
