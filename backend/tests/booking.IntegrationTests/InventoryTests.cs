using System.Net;
using System.Net.Http.Json;
using booking.Data;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace booking.IntegrationTests
{
    // The per-night counters follow every booking.
    public class InventoryTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        [Fact]
        public async Task CreateConfirmCancel_MovesTheRoomBetweenHeldBookedAndFree()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 2);
            var client = Fixture.CreateClientFor(guest);
            var checkIn = Today.AddDays(3);

            var created = await ReadBookingAsync(await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(2)));
            var afterCreate = await CountersAsync(room.Id);
            await Fixture.CreateClientFor(admin).PostAsync($"/api/bookings/{created.Id}/confirm", null, Ct);
            var afterConfirm = await CountersAsync(room.Id);
            await client.PostAsync($"/api/bookings/{created.Id}/cancel", null, Ct);
            var afterCancel = await CountersAsync(room.Id);

            Assert.Equal([(2, 0, 1), (2, 0, 1)], afterCreate);
            Assert.Equal([(2, 1, 0), (2, 1, 0)], afterConfirm);
            Assert.Equal([(2, 0, 0), (2, 0, 0)], afterCancel);
        }

        [Fact]
        public async Task CreateBooking_SoldOutNight_LeavesNoCountersBehindOnTheFreeNights()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var client = Fixture.CreateClientFor(guest);
            var checkIn = Today.AddDays(3);
            await PostBookingAsync(client, room.Id, checkIn.AddDays(1), checkIn.AddDays(2));

            var response = await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(3));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal([(1, 0, 0), (1, 0, 1), (1, 0, 0)], await CountersAsync(room.Id));
        }

        [Fact]
        public async Task Database_RefusesToOversellANight()
        {
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var night = Today.AddDays(3);

            var error = await Assert.ThrowsAsync<PostgresException>(() => Fixture.WithDbAsync(context =>
                context.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "InventoryDays" VALUES ({room.Id}, {night}, 1, 1, 1)""", Ct)));

            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }

        [Fact]
        public async Task AddRoom_RaisesTheTotalOfNightsThatAlreadyHaveBookings()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var client = Fixture.CreateClientFor(guest);
            var checkIn = Today.AddDays(5);
            await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1));

            var added = await Fixture.CreateClientFor(admin)
                .PostAsJsonAsync("/api/rooms", new { number = "N2", roomTypeId = room.Id }, Ct);
            var second = await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1));

            Assert.Equal(HttpStatusCode.Created, added.StatusCode);
            Assert.Equal(HttpStatusCode.Created, second.StatusCode);
            Assert.Equal([(2, 0, 2)], await CountersAsync(room.Id));
        }

        [Fact]
        public async Task Migration_CountsExistingBookingsIntoTheNewTable()
        {
            var database = $"legacy_{Guid.NewGuid():N}";
            await using (var admin = new NpgsqlConnection(Fixture.ConnectionString))
            {
                await admin.OpenAsync(Ct);
                await using var create = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
                await create.ExecuteNonQueryAsync(Ct);
            }
            var connectionString = new NpgsqlConnectionStringBuilder(Fixture.ConnectionString) { Database = database }.ConnectionString;
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            var (user, hotel, type) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

            await using var context = new AppDbContext(options);
            await context.GetService<IMigrator>().MigrateAsync("AddIdentityAndRefreshTokens", Ct);
            await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "Users" ("Id", "Name", "Email", "PasswordHash", "Role", "EmailConfirmed",
                    "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                VALUES ({user}, 'Guest', 'guest@example.test', 'x', 'RegularUser', false, false, false, true, 0);
                INSERT INTO "Hotels" ("Id", "Name", "Address", "City") VALUES ({hotel}, 'Old', 'Street 1', 'Lviv');
                INSERT INTO "RoomTypes" ("Id", "Name", "Capacity", "BasePrice", "HotelId")
                VALUES ({type}, 'Double', 2, 100, {hotel});
                INSERT INTO "Rooms" ("Id", "Number", "RoomTypeId")
                VALUES (gen_random_uuid(), '1', {type}), (gen_random_uuid(), '2', {type});
                INSERT INTO "Bookings" ("Id", "UserId", "RoomTypeId", "CheckIn", "CheckOut", "Status", "TotalPrice", "CreatedAt")
                SELECT gen_random_uuid(), {user}, {type}, current_date + b.from_day, current_date + b.to_day, b.status, 100, now()
                FROM (VALUES (10, 12, 'Pending'), (11, 12, 'Confirmed'), (10, 11, 'Cancelled'), (-5, -3, 'Confirmed'))
                    AS b(from_day, to_day, status);
                """, Ct);

            await context.Database.MigrateAsync(Ct);

            var days = await context.InventoryDays.OrderBy(d => d.Date).ToListAsync(Ct);
            Assert.Equal([(2, 0, 1), (2, 1, 1)], days.Select(d => (d.Total, d.Booked, d.Held)));
        }

        private Task<List<(int Total, int Booked, int Held)>> CountersAsync(Guid roomTypeId) =>
            Fixture.WithDbAsync(async context => (await context.InventoryDays
                    .Where(d => d.RoomTypeId == roomTypeId)
                    .OrderBy(d => d.Date)
                    .ToListAsync(Ct))
                .Select(d => (d.Total, d.Booked, d.Held))
                .ToList());
    }
}
