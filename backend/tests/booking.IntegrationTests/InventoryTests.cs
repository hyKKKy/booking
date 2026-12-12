using System.Net;
using System.Net.Http.Json;
using booking.Data;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace booking.IntegrationTests
{
    // The per-night counters follow every booking, and pending bookings give their room back.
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

            Assert.Equal(Fixture.Time.GetUtcNow().AddMinutes(15), created.HoldExpiresAt);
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
        public async Task ExpireHolds_OnlyAfterTheDeadline_ReleasesTheRoom()
        {
            var guest = await Data.AddUserAsync();
            var other = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var checkIn = Today.AddDays(10);
            var created = await ReadBookingAsync(
                await PostBookingAsync(Fixture.CreateClientFor(guest), room.Id, checkIn, checkIn.AddDays(2)));

            Fixture.Time.Advance(TimeSpan.FromMinutes(14));
            var early = await ExpireHoldsAsync();
            Fixture.Time.Advance(TimeSpan.FromMinutes(1));
            var due = await ExpireHoldsAsync();
            var again = await ExpireHoldsAsync();
            var rebooked = await PostBookingAsync(
                Fixture.CreateClientFor(other), room.Id, checkIn, checkIn.AddDays(2));

            Assert.Equal((0, 1, 0), (early, due, again));
            var stored = await LoadBookingAsync(created.Id);
            Assert.Equal(Status.Expired, stored.Status);
            Assert.Null(stored.HoldExpiresAt);
            Assert.Equal(HttpStatusCode.Created, rebooked.StatusCode);
        }

        [Fact]
        public async Task ConfirmAndCancel_AfterTheSweep_ReturnConflict()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));
            Fixture.Time.Advance(TimeSpan.FromDays(1));
            await ExpireHoldsAsync();

            var confirm = await Fixture.CreateClientFor(admin).PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct);
            var cancel = await Fixture.CreateClientFor(guest).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);

            Assert.Equal(HttpStatusCode.Conflict, confirm.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        }

        [Fact]
        public async Task Confirm_DeadlinePassedButNotSweptYet_ReturnsConflict()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));
            Fixture.Time.Advance(TimeSpan.FromDays(1));

            var response = await Fixture.CreateClientFor(admin).PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
        }

        [Fact]
        public async Task SweepsAndCancelsInParallel_ReleaseEachRoomExactlyOnce()
        {
            var guest = await Data.AddUserAsync();
            var client = Fixture.CreateClientFor(guest);
            var room = await Data.AddRoomTypeAsync(rooms: 5);
            var checkIn = Today.AddDays(5);
            var bookings = new List<Booking>();
            for (var i = 0; i < 5; i++)
            {
                bookings.Add(await Data.AddBookingAsync(guest, room.Id, checkIn, checkIn.AddDays(2)));
            }

            Fixture.Time.Advance(TimeSpan.FromDays(1));
            var calls = bookings
                .Select<Booking, Func<Task<int>>>(b => async () =>
                {
                    await client.PostAsync($"/api/bookings/{b.Id}/cancel", null, Ct);
                    return 0;
                })
                .Concat(Enumerable.Range(0, 3).Select<int, Func<Task<int>>>(_ => ExpireHoldsAsync));
            await RunInParallelAsync(calls);

            // A counter released twice would go negative or leave another one behind.
            Assert.Equal(0, await CountActiveBookingsAsync(room.Id));
            Assert.Equal([(5, 0, 0), (5, 0, 0)], await CountersAsync(room.Id));
        }

        [Fact]
        public async Task ExpireHolds_OneBookingCannotBeReleased_TheOthersStillExpire()
        {
            var guest = await Data.AddUserAsync();
            var broken = await Data.AddRoomTypeAsync();
            var healthy = await Data.AddRoomTypeAsync();
            var first = await Data.AddBookingAsync(guest, broken.Id, Today.AddDays(5), Today.AddDays(6));
            Fixture.Time.Advance(TimeSpan.FromMinutes(1));
            var second = await Data.AddBookingAsync(guest, healthy.Id, Today.AddDays(5), Today.AddDays(6));
            // The counter no longer matches the booking, so releasing it violates the CHECK constraint.
            await Fixture.WithDbAsync(context => context.InventoryDays
                .Where(d => d.RoomTypeId == broken.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Held, 0), Ct));
            Fixture.Time.Advance(TimeSpan.FromDays(1));

            var expired = await ExpireHoldsAsync();

            Assert.Equal(1, expired);
            Assert.Equal(Status.Pending, (await LoadBookingAsync(first.Id)).Status);
            Assert.Equal(Status.Expired, (await LoadBookingAsync(second.Id)).Status);
        }

        [Fact]
        public async Task BackgroundSweep_WhenEnabled_ExpiresDueHolds()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));
            Fixture.Time.Advance(TimeSpan.FromDays(1));

            using var host = Fixture.CreateCustomClient(new Dictionary<string, string?>
            {
                ["Bookings:ExpireHoldsInBackground"] = "true",
                ["Bookings:ExpirySweepSeconds"] = "1"
            });
            var status = Status.Pending;
            for (var attempt = 0; attempt < 100 && status == Status.Pending; attempt++)
            {
                await Task.Delay(100, Ct);
                status = (await LoadBookingAsync(booking.Id)).Status;
            }

            Assert.Equal(Status.Expired, status);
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
            var pending = await context.Bookings.SingleAsync(b => b.Status == Status.Pending, Ct);
            Assert.NotNull(pending.HoldExpiresAt);
        }

        private Task<List<(int Total, int Booked, int Held)>> CountersAsync(Guid roomTypeId) =>
            Fixture.WithDbAsync(async context => (await context.InventoryDays
                    .Where(d => d.RoomTypeId == roomTypeId)
                    .OrderBy(d => d.Date)
                    .ToListAsync(Ct))
                .Select(d => (d.Total, d.Booked, d.Held))
                .ToList());

        private async Task<int> ExpireHoldsAsync()
        {
            using var scope = Fixture.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IBookingService>().ExpireHoldsAsync(Ct);
        }
    }
}
