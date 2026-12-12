using booking.DTOs.Members;
using booking.Infrastructure;
using booking.Services.Properties;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/hotels/{hotelId:guid}/members")]
    [Authorize]
    public class HotelMembersController : ControllerBase
    {
        private readonly IMemberService _members;

        public HotelMembersController(IMemberService members)
        {
            _members = members;
        }

        [HttpGet]
        [ProducesResponseType<IReadOnlyList<MemberDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMembers(Guid hotelId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _members.GetAsync(hotelId, actor, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType<MemberDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> AddMember(Guid hotelId, AddMemberDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _members.AddAsync(hotelId, dto, actor, cancellationToken);
            return result.IsSuccess
                ? CreatedAtAction(nameof(GetMembers), new { hotelId }, result.Value)
                : this.ToProblem(result.Error!);
        }

        [HttpDelete("{userId:guid}")]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RemoveMember(Guid hotelId, Guid userId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _members.RemoveAsync(hotelId, userId, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }
    }
}
