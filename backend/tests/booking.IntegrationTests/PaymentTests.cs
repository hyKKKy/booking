using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Payments;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace booking.IntegrationTests
{
    public class PaymentTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<(User Guest, HttpClient Client, Booking Booking)> PendingBookingAsync()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));
            return (guest, Fixture.CreateClientFor(guest), booking);
        }

        private static string PaymentPath(Guid bookingId) => $"/api/bookings/{bookingId}/payment";

        [Fact]
        public async Task StartPayment_PendingBooking_UsesTheBookingTotalAndIsRepeatable()
        {
            var (_, client, booking) = await PendingBookingAsync();

            var responses = await RunInParallelAsync(Enumerable.Range(0, 4).Select<int, Func<Task<HttpResponseMessage>>>(
                _ => () => client.PostAsync(PaymentPath(booking.Id), null, Ct)));
            var payments = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<PaymentDto>(Ct)));
            var read = await client.GetFromJsonAsync<PaymentDto>(PaymentPath(booking.Id), Ct);

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            var id = Assert.Single(payments.Select(p => p!.Id).Distinct());
            Assert.Equal(id, read!.Id);
            Assert.Equal((100m, "UAH", PaymentStatus.RequiresAction), (read.Amount, read.Currency, read.Status));
            Assert.Equal(1, await Fixture.WithDbAsync(context => context.Payments.CountAsync(Ct)));
        }

        [Fact]
        public void Production_DoesNotStartWithTheFakeProviderUnlessAskedTo()
        {
            static Action<IServiceCollection> InProduction() => services =>
                services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Production" });

            var refused = Assert.ThrowsAny<Exception>(
                () => Fixture.CreateCustomClient(configureServices: InProduction()));
            using var allowed = Fixture.CreateCustomClient(
                new Dictionary<string, string?> { ["Payments:AllowFakeProvider"] = "true" }, InProduction());

            Assert.Contains("payment provider", refused.ToString());
        }

        [Fact]
        public async Task StartPayment_NotTheGuestOrNotPending_IsRefused()
        {
            var (_, client, booking) = await PendingBookingAsync();
            var stranger = Fixture.CreateClientFor(await Data.AddUserAsync());
            var admin = Fixture.CreateClientFor(await Data.AddAdminAsync());

            var byStranger = await stranger.PostAsync(PaymentPath(booking.Id), null, Ct);
            var byAdmin = await admin.PostAsync(PaymentPath(booking.Id), null, Ct);
            var anonymous = await Fixture.CreateAnonymousClient().PostAsync(PaymentPath(booking.Id), null, Ct);
            await client.PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);
            var cancelled = await client.PostAsync(PaymentPath(booking.Id), null, Ct);
            var none = await client.GetAsync(PaymentPath(booking.Id), Ct);

            Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, byAdmin.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, cancelled.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        }
    }
}
