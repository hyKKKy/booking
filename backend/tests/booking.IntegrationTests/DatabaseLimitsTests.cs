using booking.Data;
using booking.Entities;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace booking.IntegrationTests
{
    // The database is the last line of defence: it must refuse text longer than the limits
    // even when the data does not come through the API.
    public class DatabaseLimitsTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private static string Text(int length) => new('a', length);

        private static Hotel NewHotel(int name = 10, int address = 10, int city = 10, int description = 10) => new()
        {
            Name = Text(name),
            Address = Text(address),
            City = Text(city),
            Description = Text(description)
        };

        private async Task<string?> SaveAsync(Func<AppDbContext, object> build)
        {
            try
            {
                await Fixture.WithDbAsync(async context =>
                {
                    context.Add(build(context));
                    await context.SaveChangesAsync(Ct);
                });
                return null;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg)
            {
                return pg.SqlState;
            }
        }

        [Fact]
        public async Task Hotel_TextAtTheLimits_IsStored()
        {
            Assert.Null(await SaveAsync(_ => NewHotel(name: 100, address: 200, city: 100, description: 500)));
        }

        [Theory]
        [InlineData("name")]
        [InlineData("address")]
        [InlineData("city")]
        [InlineData("description")]
        public async Task Hotel_TextOneOverTheLimit_IsRejectedByTheDatabase(string field)
        {
            var hotel = field switch
            {
                "name" => NewHotel(name: 101),
                "address" => NewHotel(address: 201),
                "city" => NewHotel(city: 101),
                _ => NewHotel(description: 501)
            };

            Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, await SaveAsync(_ => hotel));
        }

        [Fact]
        public async Task RoomType_NameAndDescriptionOverTheLimit_AreRejectedByTheDatabase()
        {
            var hotelId = await Data.AddHotelAsync();

            var longName = await SaveAsync(_ => new RoomType { Name = Text(51), Capacity = 2, BasePrice = 10, HotelId = hotelId });
            var longDescription = await SaveAsync(_ => new RoomType
            {
                Name = "Double",
                Capacity = 2,
                BasePrice = 10,
                HotelId = hotelId,
                Description = Text(201)
            });
            var atLimits = await SaveAsync(_ => new RoomType
            {
                Name = Text(50),
                Capacity = 2,
                BasePrice = 10,
                HotelId = hotelId,
                Description = Text(200)
            });

            Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, longName);
            Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, longDescription);
            Assert.Null(atLimits);
        }

        [Fact]
        public async Task Room_NumberOverTheLimit_IsRejectedByTheDatabase()
        {
            var room = await Data.AddRoomTypeAsync(rooms: 0);

            var tooLong = await SaveAsync(_ => new Room { Number = Text(7), RoomTypeId = room.Id });
            var atLimit = await SaveAsync(_ => new Room { Number = Text(6), RoomTypeId = room.Id });

            Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, tooLong);
            Assert.Null(atLimit);
        }

        [Fact]
        public async Task User_EmailInMixedCase_IsRejectedByTheDatabase()
        {
            var mixed = await SaveAsync(_ => new User { Name = "Guest", Email = "Guest@Example.test", PasswordHash = "x" });
            var lower = await SaveAsync(_ => new User { Name = "Guest", Email = "guest@example.test", PasswordHash = "x" });

            Assert.Equal(PostgresErrorCodes.CheckViolation, mixed);
            Assert.Null(lower);
        }
    }
}
