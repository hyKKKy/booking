using System.Net;
using System.Net.Http.Json;
using System.Text;
using booking.DTOs.Payments;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace booking.IntegrationTests
{
    // Only a signed provider event confirms a booking, and each event has its effect once.
    public class PaymentWebhookTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private FakePaymentGateway Gateway => Fixture.Services.GetRequiredService<FakePaymentGateway>();

        private async Task<(Booking Booking, ProviderEvent Event)> StartedPaymentAsync()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));
            await Fixture.CreateClientFor(guest).PostAsync($"/api/bookings/{booking.Id}/payment", null, Ct);
            var paymentId = await Fixture.WithDbAsync(context =>
                context.Payments.Where(p => p.BookingId == booking.Id).Select(p => p.ProviderPaymentId).SingleAsync(Ct));
            return (booking, new ProviderEvent("evt_1", ProviderEvent.Succeeded, paymentId, 100m, "UAH"));
        }

        private Task<HttpResponseMessage> SendAsync(byte[] body, string? signature)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhooks/fake")
            {
                Content = new ByteArrayContent(body)
            };
            if (signature != null)
            {
                request.Headers.Add("X-Signature", signature);
            }

            return Fixture.CreateAnonymousClient().SendAsync(request, Ct);
        }

        private Task<HttpResponseMessage> SendAsync(ProviderEvent providerEvent)
        {
            var (body, signature) = Gateway.Sign(providerEvent);
            return SendAsync(body, signature);
        }

        private Task<PaymentStatus> PaymentStatusAsync(Guid bookingId) =>
            Fixture.WithDbAsync(context =>
                context.Payments.Where(p => p.BookingId == bookingId).Select(p => p.Status).SingleAsync(Ct));

        [Fact]
        public async Task Succeeded_ConfirmsTheBookingOnce_HoweverOftenItIsDelivered()
        {
            var (booking, paid) = await StartedPaymentAsync();

            var responses = await RunInParallelAsync(Enumerable.Range(0, 5)
                .Select<int, Func<Task<HttpResponseMessage>>>(_ => () => SendAsync(paid)));
            var night = await Fixture.WithDbAsync(context => context.InventoryDays.SingleAsync(Ct));

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.Equal(Status.Confirmed, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(PaymentStatus.Succeeded, await PaymentStatusAsync(booking.Id));
            Assert.Equal((1, 0), (night.Booked, night.Held));
        }

        [Fact]
        public async Task BadSignatureOrOldOne_IsRefusedAndChangesNothing()
        {
            var (booking, paid) = await StartedPaymentAsync();
            var (body, signature) = Gateway.Sign(paid);
            var tampered = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("100", "1"));

            var unsigned = await SendAsync(body, null);
            var garbage = await SendAsync(body, "t=abc,v1=00");
            var changed = await SendAsync(tampered, signature);
            Fixture.Time.Advance(TimeSpan.FromMinutes(6));
            var replayed = await SendAsync(body, signature);

            Assert.All(
                [unsigned, garbage, changed, replayed],
                r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
            Assert.False(await Fixture.WithDbAsync(context => context.WebhookEvents.AnyAsync(Ct)));
        }

        [Fact]
        public async Task UnknownPayment_IsNotRecorded_SoTheProviderCanRetry()
        {
            var (booking, paid) = await StartedPaymentAsync();

            var unknown = await SendAsync(paid with { PaymentId = "fake_nothing" });
            var right = await SendAsync(paid);

            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            Assert.Equal(HttpStatusCode.OK, right.StatusCode);
            Assert.Equal(Status.Confirmed, (await LoadBookingAsync(booking.Id)).Status);
        }

        [Theory]
        [InlineData(1, "UAH")]
        [InlineData(100, "USD")]
        public async Task WrongAmount_IsKeptForReviewAndConfirmsNothing(int amount, string currency)
        {
            var (booking, paid) = await StartedPaymentAsync();

            var response = await SendAsync(paid with { Amount = amount, Currency = currency });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(PaymentStatus.NeedsReview, await PaymentStatusAsync(booking.Id));
        }

        [Fact]
        public async Task OtherEventTypes_AreAcknowledgedAndIgnored()
        {
            var (booking, paid) = await StartedPaymentAsync();

            var response = await SendAsync(paid with { Id = "evt_declined", Type = "payment.failed" });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(PaymentStatus.RequiresAction, await PaymentStatusAsync(booking.Id));
        }

        [Fact]
        public async Task DevPayEndpoint_OutsideDevelopment_DoesNotExist()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));

            var response = await Fixture.CreateClientFor(guest)
                .PostAsync($"/api/dev/bookings/{booking.Id}/pay", null, Ct);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
        }
    }
}
