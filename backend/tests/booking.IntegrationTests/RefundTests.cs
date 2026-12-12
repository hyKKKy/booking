using System.Net;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Bookings;
using booking.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace booking.IntegrationTests
{
    // Money for a booking that does not happen goes back, once.
    public class RefundTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private FakePaymentGateway Gateway => Fixture.Services.GetRequiredService<FakePaymentGateway>();

        private async Task<(HttpClient Guest, Booking Booking, ProviderEvent Paid)> StartedPaymentAsync()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));
            var client = Fixture.CreateClientFor(guest);
            await client.PostAsync($"/api/bookings/{booking.Id}/payment", null, Ct);
            var paymentId = await Fixture.WithDbAsync(context =>
                context.Payments.Where(p => p.BookingId == booking.Id).Select(p => p.ProviderPaymentId).SingleAsync(Ct));
            return (client, booking, new ProviderEvent("evt_1", ProviderEvent.Succeeded, paymentId, 100m, "UAH"));
        }

        private async Task<HttpStatusCode> DeliverAsync(ProviderEvent providerEvent)
        {
            var (body, signature) = Gateway.Sign(providerEvent);
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhooks/fake")
            {
                Content = new ByteArrayContent(body)
            };
            request.Headers.Add("X-Signature", signature);
            return (await Fixture.CreateAnonymousClient().SendAsync(request, Ct)).StatusCode;
        }

        private Task<HttpResponseMessage> CancelAsync(HttpClient client, Booking booking) =>
            client.PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);

        private async Task<int> SendRefundsAsync()
        {
            using var scope = Fixture.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IPaymentService>().SendDueRefundsAsync(Ct);
        }

        private async Task<int> ExpireHoldsAsync()
        {
            using var scope = Fixture.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IBookingService>().ExpireHoldsAsync(Ct);
        }

        private Task<PaymentStatus> PaymentStatusAsync(Booking booking) =>
            Fixture.WithDbAsync(context =>
                context.Payments.Where(p => p.BookingId == booking.Id).Select(p => p.Status).SingleAsync(Ct));

        [Fact]
        public async Task CancellingAPaidBooking_RefundsItOnce()
        {
            var (guest, booking, paid) = await StartedPaymentAsync();
            await DeliverAsync(paid);

            var cancelled = await CancelAsync(guest, booking);
            var due = await PaymentStatusAsync(booking);
            var first = await SendRefundsAsync();
            var second = await SendRefundsAsync();

            Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
            Assert.Equal(PaymentStatus.RefundPending, due);
            Assert.Equal((1, 0), (first, second));
            Assert.Equal(PaymentStatus.Refunded, await PaymentStatusAsync(booking));
        }

        [Fact]
        public async Task CancellingAnUnpaidBooking_RefundsNothing()
        {
            var (guest, booking, _) = await StartedPaymentAsync();

            await CancelAsync(guest, booking);

            Assert.Equal(0, await SendRefundsAsync());
            Assert.Equal(PaymentStatus.RequiresAction, await PaymentStatusAsync(booking));
        }

        [Fact]
        public async Task PaymentAfterTheBookingWasCancelled_IsRefundedAndDoesNotReviveIt()
        {
            var (guest, booking, paid) = await StartedPaymentAsync();
            await CancelAsync(guest, booking);

            var delivered = await DeliverAsync(paid);

            Assert.Equal(HttpStatusCode.OK, delivered);
            Assert.Equal(Status.Cancelled, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(booking));
        }

        [Fact]
        public async Task GuestCannotCancelAPaidStayThatHasStarted_ButTheHotelCan()
        {
            var (guest, booking, paid) = await StartedPaymentAsync();
            await DeliverAsync(paid);
            Fixture.Time.Advance(TimeSpan.FromDays(5));

            var byGuest = await CancelAsync(guest, booking);
            var kept = await PaymentStatusAsync(booking);
            var byAdmin = await CancelAsync(Fixture.CreateClientFor(await Data.AddAdminAsync()), booking);

            Assert.Equal(HttpStatusCode.Conflict, byGuest.StatusCode);
            Assert.Equal(PaymentStatus.Succeeded, kept);
            Assert.Equal(HttpStatusCode.NoContent, byAdmin.StatusCode);
            Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(booking));
        }

        [Fact]
        public async Task PaymentAfterTheHoldExpired_IsRefunded()
        {
            var (_, booking, paid) = await StartedPaymentAsync();
            Fixture.Time.Advance(TimeSpan.FromDays(2));
            await ExpireHoldsAsync();

            await DeliverAsync(paid);

            Assert.Equal(Status.Expired, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(booking));
        }

        [Fact]
        public async Task PaymentAndExpiryAtTheSameMoment_EndPaidOrRefunded()
        {
            for (var round = 0; round < 10; round++)
            {
                await Fixture.ResetAsync();
                var (_, booking, paid) = await StartedPaymentAsync();
                Fixture.Time.Advance(TimeSpan.FromDays(2));

                await RunInParallelAsync<int>(
                [
                    ExpireHoldsAsync,
                    async () => (int)await DeliverAsync(paid)
                ]);

                var status = (await LoadBookingAsync(booking.Id)).Status;
                var expected = status == Status.Confirmed ? PaymentStatus.Succeeded : PaymentStatus.RefundPending;
                Assert.Contains(status, new[] { Status.Confirmed, Status.Expired });
                Assert.Equal(expected, await PaymentStatusAsync(booking));
            }
        }

        [Fact]
        public async Task PaymentOfABookingAnAdminConfirmed_IsRefunded()
        {
            var (_, booking, paid) = await StartedPaymentAsync();
            var admin = Fixture.CreateClientFor(await Data.AddAdminAsync());
            await admin.PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct);

            await DeliverAsync(paid);

            Assert.Equal(Status.Confirmed, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(booking));
        }

        [Fact]
        public async Task RefundTheProviderRefuses_StaysDueAndIsSentLater()
        {
            var (guest, booking, paid) = await StartedPaymentAsync();
            await DeliverAsync(paid);
            await CancelAsync(guest, booking);

            int whileRefused;
            using (var scope = Fixture.Services.CreateScope())
            {
                var broken = ActivatorUtilities.CreateInstance<PaymentService>(
                    scope.ServiceProvider, new RefusingGateway());
                whileRefused = await broken.SendDueRefundsAsync(Ct);
            }

            Assert.Equal(0, whileRefused);
            Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(booking));
            Assert.Equal(1, await SendRefundsAsync());
        }

        private sealed class RefusingGateway : IPaymentGateway
        {
            public string Name => FakePaymentGateway.ProviderName;

            public Task<ProviderIntent> CreateIntentAsync(
                decimal amount, string currency, string idempotencyKey, CancellationToken cancellationToken) =>
                throw new NotSupportedException();

            public Task RefundAsync(
                string paymentId, decimal amount, string currency, string idempotencyKey,
                CancellationToken cancellationToken) =>
                throw new HttpRequestException("The provider is down.");

            public ProviderEvent? ParseWebhook(byte[] body, string? signature) => null;
        }

        [Fact]
        public async Task PaymentAndCancellationAtTheSameMoment_NeverKeepTheMoneyOfACancelledBooking()
        {
            for (var round = 0; round < 10; round++)
            {
                await Fixture.ResetAsync();
                var (guest, booking, paid) = await StartedPaymentAsync();

                var results = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await CancelAsync(guest, booking)).StatusCode,
                    () => DeliverAsync(paid)
                ]);
                // One delivery is enough; only the guest may have to press cancel again.
                Assert.Equal(HttpStatusCode.OK, results[1]);
                if (results[0] != HttpStatusCode.NoContent)
                {
                    Assert.Equal(HttpStatusCode.NoContent, (await CancelAsync(guest, booking)).StatusCode);
                }

                var night = await Fixture.WithDbAsync(context => context.InventoryDays.SingleAsync(Ct));
                Assert.Equal(PaymentStatus.RefundPending, await PaymentStatusAsync(booking));
                Assert.Equal((0, 0), (night.Booked, night.Held));
            }
        }
    }
}
