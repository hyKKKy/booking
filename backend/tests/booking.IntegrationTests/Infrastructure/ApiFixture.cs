using System.Net.Http.Headers;
using System.Security.Cryptography;
using booking.Data;
using booking.Entities;
using booking.Services.Auth;
using booking.Services.Email;
using booking.Services.Storage;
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

        // What the application handed to the mail server.
        public RecordingEmailTransport Emails { get; } = new();

        // The files the application stored.
        public InMemoryFileStorage Files { get; } = new();

        // The application's clock. Every test starts at StartTime and moves it with Time.Advance.
        public FakeTimeProvider Time => _clock.Current;

        public IServiceProvider Services => _factory!.Services;

        public string ConnectionString => _database.GetConnectionString();

        public async ValueTask InitializeAsync()
        {
            await _database.StartAsync();
            _factory = new ApiFactory(_database.GetConnectionString(), _clock, Emails, Files);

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
            Emails.Reset();
            Files.Reset();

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

        // A separate host on the same database with other settings or services (new counters, fresh state).
        // Pass a user to send that user's token.
        public HttpClient CreateCustomClient(
            IDictionary<string, string?>? settings = null,
            Action<IServiceCollection>? configureServices = null,
            User? user = null)
        {
            var factory = _factory!.WithWebHostBuilder(builder =>
            {
                foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
                {
                    builder.UseSetting(key, value);
                }

                if (configureServices is not null)
                {
                    builder.ConfigureServices(configureServices);
                }
            });
            var client = factory.CreateClient();
            if (user is not null)
            {
                using var scope = Services.CreateScope();
                var token = scope.ServiceProvider.GetRequiredService<ITokenService>().GenerateToken(user);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            return client;
        }

        // One new host, one client per user: the clients share the host's rate limit counters.
        public IReadOnlyList<HttpClient> CreateCustomClients(IDictionary<string, string?> settings, params User[] users)
        {
            var factory = _factory!.WithWebHostBuilder(builder =>
            {
                foreach (var (key, value) in settings)
                {
                    builder.UseSetting(key, value);
                }
            });
            using var scope = Services.CreateScope();
            var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
            return users.Select(user =>
            {
                var client = factory.CreateClient();
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GenerateToken(user));
                return client;
            }).ToList();
        }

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

        private sealed class ApiFactory(string connectionString, TimeProvider time, RecordingEmailTransport emails, InMemoryFileStorage files)
            : WebApplicationFactory<Program>
        {
            // A random key per run: nothing here is a real secret.
            private readonly string _jwtKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
                builder.UseSetting("Jwt:Key", _jwtKey);
                // The fake clock must not race a background sweep; tests run the sweep themselves.
                builder.UseSetting("Bookings:ExpireHoldsInBackground", "false");
                builder.UseSetting("Payments:RefundInBackground", "false");
                // No mail server: tests run the sender themselves, with a transport that records.
                builder.UseSetting("Email:Host", "smtp.example.test");
                builder.UseSetting("Email:FromAddress", "no-reply@example.test");
                builder.UseSetting("Email:WebBaseUrl", "https://web.example.test");
                builder.UseSetting("Email:SendInBackground", "false");

                // Required settings, never used: tests keep files in memory. S3FileStorageTests cover the real client.
                builder.UseSetting("Storage:ServiceUrl", "http://storage.example.test");
                builder.UseSetting("Storage:AccessKey", "test");
                builder.UseSetting("Storage:SecretKey", "test");
                builder.UseSetting("Storage:Bucket", "test");

                // Rate limits are out of the way for ordinary tests; RateLimitingTests set low ones.
                builder.UseSetting("RateLimiting:AuthPerMinute", "100000");
                builder.UseSetting("RateLimiting:SessionPerMinute", "100000");
                builder.UseSetting("RateLimiting:SearchPerMinute", "100000");
                builder.UseSetting("RateLimiting:BookingWritePerMinute", "100000");
                builder.UseSetting("RateLimiting:BookingReadPerMinute", "100000");
                builder.UseSetting("RateLimiting:PartnerWritePerMinute", "100000");
                builder.UseSetting("RateLimiting:EmailPerMinute", "100000");
                builder.UseSetting("RateLimiting:MediaPerMinute", "100000");
                builder.UseSetting("RateLimiting:WebhookPerMinute", "100000");

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(time);
                    services.RemoveAll<IEmailTransport>();
                    services.AddSingleton<IEmailTransport>(emails);
                    services.RemoveAll<IFileStorage>();
                    services.AddSingleton<IFileStorage>(files);
                });
            }
        }
    }
}
