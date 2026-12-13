using System.Net;
using System.Net.Http.Json;
using booking.Data;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace booking.IntegrationTests
{
    public class IdentityMigrationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        [Fact]
        public async Task AccountCreatedBeforeIdentity_CanStillSignInAfterTheMigration()
        {
            // A separate database, migrated only up to the schema that existed before Identity.
            var database = $"legacy_{Guid.NewGuid():N}";
            await using (var admin = new NpgsqlConnection(Fixture.ConnectionString))
            {
                await admin.OpenAsync(Ct);
                await using var create = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
                await create.ExecuteNonQueryAsync(Ct);
            }
            var connectionString = new NpgsqlConnectionStringBuilder(Fixture.ConnectionString) { Database = database }.ConnectionString;
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            var hash = BCrypt.Net.BCrypt.HashPassword("old-password");

            await using (var context = new AppDbContext(options))
            {
                await context.GetService<IMigrator>().MigrateAsync("AddUserColumnLimits", Ct);
                await context.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "Users" ("Id", "Name", "Email", "PasswordHash", "Role")
                    VALUES ({Guid.NewGuid()}, 'Old Guest', 'old@example.test', {hash}, 'RegularUser')
                    """, Ct);

                await context.Database.MigrateAsync(Ct);
            }

            var client = Fixture.CreateCustomClient(
                new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = connectionString });
            var login = await client.PostAsJsonAsync(
                "/api/auth/login", new { email = "old@example.test", password = "old-password" }, Ct);
            var duplicate = await client.PostAsJsonAsync(
                "/api/auth/register", new { name = "Again", email = "old@example.test", password = "new-password" }, Ct);

            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }
        [Fact]
        public async Task HotelAddedBeforeCreatorsWereStored_CountsAgainstItsOwner()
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
            var (owner, manager, hotel) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

            await using var context = new AppDbContext(options);
            await context.GetService<IMigrator>().MigrateAsync("AddRefundAttempt", Ct);
            foreach (var (id, email) in new[] { (owner, "owner@example.test"), (manager, "manager@example.test") })
            {
                await context.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "Users" ("Id", "Name", "Email", "Role", "EmailConfirmed", "PhoneNumberConfirmed",
                        "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                    VALUES ({id}, 'Old Partner', {email}, 'RegularUser', false, false, false, true, 0)
                    """, Ct);
            }
            await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "Hotels" ("Id", "Name", "Address", "City", "Status")
                VALUES ({hotel}, 'Old Hotel', 'Main street 1', 'Lviv', 'PendingReview');
                INSERT INTO "HotelMembers" ("HotelId", "UserId", "Role")
                VALUES ({hotel}, {manager}, 'Manager'), ({hotel}, {owner}, 'Owner')
                """, Ct);

            await context.Database.MigrateAsync(Ct);

            Assert.Equal(owner, (await context.Hotels.SingleAsync(Ct)).CreatedByUserId);
        }
    }
}
