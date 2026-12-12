using booking.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace booking.Controllers
{
    // Plays the part of the provider on a developer's machine: "the guest has paid".
    // Answers 404 outside the Development environment.
    [ApiController]
    [Route("api/dev/bookings/{bookingId:guid}/pay")]
    [Authorize]
    public class DevPaymentsController : ControllerBase
    {
        private readonly FakePaymentGateway _gateway;
        private readonly IPaymentService _payments;
        private readonly IHostEnvironment _environment;

        public DevPaymentsController(FakePaymentGateway gateway, IPaymentService payments, IHostEnvironment environment)
        {
            _gateway = gateway;
            _payments = payments;
            _environment = environment;
        }

        [HttpPost]
        public async Task<IActionResult> Pay(Guid bookingId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (!_environment.IsDevelopment() || actor == null)
            {
                return NotFound();
            }

            var payment = await _payments.StartAsync(bookingId, actor, cancellationToken);
            if (!payment.IsSuccess)
            {
                return this.ToProblem(payment.Error!);
            }

            var paymentId = await _payments.GetProviderPaymentIdAsync(payment.Value!.Id, cancellationToken);
            var (body, signature) = _gateway.Sign(new ProviderEvent(
                $"dev_{Guid.NewGuid():N}", ProviderEvent.Succeeded, paymentId,
                payment.Value.Amount, payment.Value.Currency));
            // Through the same verification and processing as a real webhook.
            var result = await _payments.HandleAsync(_gateway.ParseWebhook(body, signature)!, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }
    }
}
