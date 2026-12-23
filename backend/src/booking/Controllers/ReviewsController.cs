using booking.Common;
using booking.DTOs.Reviews;
using booking.Infrastructure;
using booking.Services.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    public class ReviewsController(IReviewService reviews) : ControllerBase
    {
        [HttpPost("api/bookings/{bookingId:guid}/review")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType<ReviewDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create(Guid bookingId, CreateReviewDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await reviews.CreateAsync(bookingId, actor.UserId, dto, cancellationToken);
            return result.IsSuccess
                ? CreatedAtAction(nameof(GetForBooking), new { bookingId }, result.Value)
                : this.ToProblem(result.Error!);
        }

        [HttpGet("api/bookings/{bookingId:guid}/review")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType<ReviewDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetForBooking(Guid bookingId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await reviews.GetForBookingAsync(bookingId, actor.UserId, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpGet("api/hotels/{hotelId:guid}/reviews")]
        [EnableRateLimiting(RateLimitPolicies.Search)]
        [ProducesResponseType<ReviewDto[]>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetForHotel(
            Guid hotelId, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            var result = await reviews.GetForHotelAsync(hotelId, this.GetActor(), paging, cancellationToken);
            return result.IsSuccess ? this.PagedOk(result.Value!) : this.ToProblem(result.Error!);
        }

        [HttpGet("api/hotels/{hotelId:guid}/reviews/summary")]
        [EnableRateLimiting(RateLimitPolicies.Search)]
        [ProducesResponseType<ReviewSummaryDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetSummary(Guid hotelId, CancellationToken cancellationToken)
        {
            var result = await reviews.GetSummaryAsync(hotelId, this.GetActor(), cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpPost("api/reviews/{id:guid}/hide")]
        [Authorize(Roles = "Admin")]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Hide(Guid id, CancellationToken cancellationToken) => SetHiddenAsync(id, true, cancellationToken);

        [HttpPost("api/reviews/{id:guid}/restore")]
        [Authorize(Roles = "Admin")]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken) => SetHiddenAsync(id, false, cancellationToken);

        private async Task<IActionResult> SetHiddenAsync(Guid id, bool hidden, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await reviews.SetHiddenAsync(id, hidden, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }
    }
}
