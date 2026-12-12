using booking.DTOs.Prices;
using booking.Infrastructure;
using booking.Services.Pricing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/roomtypes/{roomTypeId:guid}/prices")]
    [Authorize]
    public class PricesController : ControllerBase
    {
        private readonly IPriceOverrideService _prices;

        public PricesController(IPriceOverrideService prices)
        {
            _prices = prices;
        }

        [HttpGet]
        [ProducesResponseType<IReadOnlyList<NightlyPriceDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPrices(
            Guid roomTypeId, [FromQuery] DateRangeDto range, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _prices.GetAsync(roomTypeId, range, actor, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpPut]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> SetPrices(
            Guid roomTypeId, SetPricesDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _prices.SetAsync(roomTypeId, dto, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        [HttpDelete]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> RemovePrices(
            Guid roomTypeId, [FromQuery] DateRangeDto range, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _prices.RemoveAsync(roomTypeId, range, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }
    }
}
