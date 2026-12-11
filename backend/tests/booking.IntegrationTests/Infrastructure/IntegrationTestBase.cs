using System.Net.Http.Json;
using booking.DTOs.Bookings;
using booking.Entities;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests.Infrastructure
{
    public abstract class IntegrationTestBase(ApiFixture fixture) : IAsyncLifetime
    {
        protected ApiFixture Fixture { get; } = fixture;

        protected TestData Data { get; } = new(fixture);

        protected static CancellationToken Ct => TestContext.Current.CancellationToken;

        // "Today" of the application: tests move it with Fixture.Time.Advance.
        protected DateOnly Today => DateOnly.FromDateTime(Fixture.Time.GetUtcNow().UtcDateTime);

        public ValueTask InitializeAsync() => new(Fixture.ResetAsync());

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        protected Task<HttpResponseMessage> PostBookingAsync(
            HttpClient client,
            Guid roomTypeId,
            DateOnly checkIn,
            DateOnly checkOut) =>
            client.PostAsJsonAsync(
                "/api/bookings",
                new { roomTypeId, checkIn, checkOut },
                Ct);

        protected static async Task<BookingDto> ReadBookingAsync(HttpResponseMessage response)
        {
            var booking = await response.Content.ReadFromJsonAsync<BookingDto>(Ct);
            return booking ?? throw new InvalidOperationException("Response had no booking.");
        }

        protected Task<Booking> LoadBookingAsync(Guid id) =>
            Fixture.WithDbAsync(context => context.Bookings.AsNoTracking().SingleAsync(b => b.Id == id, Ct));

        protected Task<int> CountActiveBookingsAsync(Guid roomTypeId) =>
            Fixture.WithDbAsync(context => context.Bookings.CountAsync(
                b => b.RoomTypeId == roomTypeId && Booking.ActiveStatuses.Contains(b.Status), Ct));

        // Releases all calls together once every one of them is ready, and returns their results.
        protected static async Task<T[]> RunInParallelAsync<T>(IEnumerable<Func<Task<T>>> calls)
        {
            var list = calls.ToList();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = list.Select(call => Task.Run(async () =>
            {
                await gate.Task;
                return await call();
            }, Ct)).ToList();

            gate.SetResult();
            return await Task.WhenAll(tasks);
        }
    }
}
