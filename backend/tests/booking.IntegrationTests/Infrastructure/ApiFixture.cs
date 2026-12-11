using System.Net.Http.Headers;
using System.Security.Cryptography;
using booking.Data;
using booking.Entities;
using booking.Services.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace booking.IntegrationTests.Infrastructure
{
    // One PostgreSQL container and one API host for the whole test run.
    // Every test starts from an empty database (see ResetAsync).
    public sealed class ApiFixture : IAsyncLifetime
    {
        private static readonly DateTimeOffset StartTime = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);

        private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();
        private ApiFactory? _factory;
        private Respawner? _respawner;

        private readonly SwitchableTimeProvider _clock = new(new FakeTimeProvider(StartTime));

        // The application's clock. Every test starts at StartTime and moves it with Time.Advance.
        public FakeTimeProvider Time => _clock.Current;

        public IServiceProvider Services => _factory!.Services;

        public async ValueTask InitializeAsync()
        {
            await _database.StartAsync();
            _factory = new ApiFactory(_database.GetConnectionString(), _clock);

            // The real migrations are applied, not EnsureCreated, so the schema is the one that ships.
            using (var scope = Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await context.Database.MigrateAsync();
            }

            await using var connection = new NpgsqlConnection(_database.GetConnectionString());
            await connection.OpenAsync();
            _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                SchemasToInclude = ["public"],
                TablesToIgnore = [new Respawn.Graph.Table("__EFMigrationsHistory")]
            });
        }

        public async ValueTask DisposeAsync()
        {
            _factory?.Dispose();
            await _database.DisposeAsync();
        }

        public async Task ResetAsync()
        {
            _clock.Current = new FakeTimeProvider(StartTime);

            await using var connection = new NpgsqlConnection(_database.GetConnectionString());
            await connection.OpenAsync();
            await _respawner!.ResetAsync(connection);
        }

        // Runs code with a database context of its own, for seeding and for asserting on stored state.
        public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
        {
            using var scope = Services.CreateScope();
            return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        public Task WithDbAsync(Func<AppDbContext, Task> action) =>
            WithDbAsync<object?>(async context =>
            {
                await action(context);
                return null;
            });

        public HttpClient CreateAnonymousClient() => _factory!.CreateClient();

        // The OpenAPI document and Swagger UI exist only in the Development environment.
        public HttpClient CreateDevelopmentClient() =>
            _factory!.WithWebHostBuilder(builder => builder.UseEnvironment("Development")).CreateClient();

        // A client signed in as the given user, with a token from the application's own token service.
        public HttpClient CreateClientFor(User user)
        {
            using var scope = Services.CreateScope();
            var token = scope.ServiceProvider.GetRequiredService<ITokenService>().GenerateToken(user);

            var client = _factory!.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        private sealed class ApiFactory(string connectionString, TimeProvider time) : WebApplicationFactory<Program>
        {
            // A random key per run: nothing here is a real secret.
            private readonly string _jwtKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
                builder.UseSetting("Jwt:Key", _jwtKey);

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(time);
                });
            }
        }
    }
}
