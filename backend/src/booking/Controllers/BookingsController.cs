using booking.Common;
using System.Security.Claims;
using booking.DTOs.Bookings;
using booking.Entities.Enums;
using booking.Services.Bookings;
using Microsoft.AspNetCore.Authorization;
using booking.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IBookingService _bookingService;

        public BookingsController(IBookingService bookingService)
        {
            _bookingService = bookingService;
        }

        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateBooking(CreateBookingDto dto, CancellationToken cancellationToken)
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized();
            }

            var result = await _bookingService.CreateAsync(userId, dto, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return CreatedAtAction(nameof(GetBooking), new { id = result.Value!.Id }, result.Value);
        }

        [HttpGet("my")]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType<IReadOnlyList<BookingDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetMyBookings([FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized();
            }

            return this.PagedOk(await _bookingService.GetForUserAsync(userId, paging, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetBooking(Guid id, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _bookingService.GetByIdAsync(id, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return Ok(result.Value);
        }

        [HttpPost("{id:guid}/cancel")]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelBooking(Guid id, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _bookingService.CancelAsync(id, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return NoContent();
        }

        [HttpPost("{id:guid}/confirm")]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ConfirmBooking(Guid id, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _bookingService.ConfirmAsync(id, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return NoContent();
        }

        [HttpPost("{id:guid}/check-in")]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CheckIn(Guid id, CheckInDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _bookingService.CheckInAsync(id, dto.RoomId, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return NoContent();
        }

        [HttpPost("{id:guid}/check-out")]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CheckOut(Guid id, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _bookingService.CheckOutAsync(id, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return NoContent();
        }

        [HttpGet("~/api/hotels/{hotelId:guid}/bookings")]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType<IReadOnlyList<HotelBookingDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetHotelBookings(
            Guid hotelId, [FromQuery] Status? status, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _bookingService.GetForHotelAsync(hotelId, status, actor, paging, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return this.PagedOk(result.Value!);
        }

        // The user id comes only from the validated token, never from the request body.
        private bool TryGetUserId(out Guid userId) =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
