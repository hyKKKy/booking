using booking.DTOs.Payments;
using booking.Infrastructure;
using booking.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/bookings/{bookingId:guid}/payment")]
    [Authorize]
    public class PaymentsController : ControllerBase
    {
        private readonly IPaymentService _payments;

        public PaymentsController(IPaymentService payments)
        {
            _payments = payments;
        }

        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> StartPayment(Guid bookingId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _payments.StartAsync(bookingId, actor, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpGet]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPayment(Guid bookingId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _payments.GetAsync(bookingId, actor, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }
    }
}
