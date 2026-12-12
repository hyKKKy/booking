using booking.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace booking.Controllers
{
    // Called by the payment provider, not by users: the signature is the authentication.
    [ApiController]
    [Route("api/payments/webhooks")]
    [AllowAnonymous]
    public class PaymentWebhooksController : ControllerBase
    {
        public const string SignatureHeader = "X-Signature";

        private readonly IPaymentGateway _gateway;
        private readonly IPaymentService _payments;

        public PaymentWebhooksController(IPaymentGateway gateway, IPaymentService payments)
        {
            _gateway = gateway;
            _payments = payments;
        }

        [HttpPost("{provider}")]
        [RequestSizeLimit(64 * 1024)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Receive(string provider, CancellationToken cancellationToken)
        {
            if (provider != _gateway.Name)
            {
                return NotFound();
            }

            // The signature covers the exact bytes, so the body is read raw rather than bound to a model.
            using var body = new MemoryStream();
            await Request.Body.CopyToAsync(body, cancellationToken);
            var providerEvent = _gateway.ParseWebhook(body.ToArray(), Request.Headers[SignatureHeader]);
            if (providerEvent == null)
            {
                return Unauthorized();
            }

            var result = await _payments.HandleAsync(providerEvent, cancellationToken);
            return result.IsSuccess ? Ok() : this.ToProblem(result.Error!);
        }
    }
}
