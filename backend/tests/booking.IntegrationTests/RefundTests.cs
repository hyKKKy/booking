using System.Net;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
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
                // The provider repeats a delivery that was not accepted; the guest may press cancel again.
                if (results[1] != HttpStatusCode.OK)
                {
                    Assert.Equal(HttpStatusCode.OK, await DeliverAsync(paid));
                }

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
