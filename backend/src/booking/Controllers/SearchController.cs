using booking.DTOs.Search;
using booking.Services.Search;
using booking.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    public class SearchController : ControllerBase
    {
        private readonly ISearchService _searchService;

        public SearchController(ISearchService searchService)
        {
            _searchService = searchService;
        }

        // Public: guests look for a room before they sign in.
        // The result is advisory; creating the booking checks availability again.
        [HttpGet("room-types")]
        [ProducesResponseType<IReadOnlyList<RoomTypeSearchResultDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> SearchRoomTypes(
            [FromQuery] SearchRoomTypesQuery query,
            CancellationToken cancellationToken)
        {
            var result = await _searchService.SearchRoomTypesAsync(query, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return Ok(result.Value);
        }
    }
}
