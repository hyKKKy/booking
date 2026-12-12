using booking.DTOs.Invitations;
using booking.Infrastructure;
using booking.Services.Properties;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/hotels/{hotelId:guid}/invitations")]
    [Authorize]
    public class HotelInvitationsController : ControllerBase
    {
        private readonly IInvitationService _invitations;

        public HotelInvitationsController(IInvitationService invitations)
        {
            _invitations = invitations;
        }

        [HttpGet]
        [ProducesResponseType<IReadOnlyList<InvitationDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetInvitations(Guid hotelId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _invitations.GetAsync(hotelId, actor, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType<CreatedInvitationDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateInvitation(
            Guid hotelId, CreateInvitationDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _invitations.CreateAsync(hotelId, dto, actor, cancellationToken);
            return result.IsSuccess
                ? CreatedAtAction(nameof(GetInvitations), new { hotelId }, result.Value)
                : this.ToProblem(result.Error!);
        }

        [HttpDelete("{invitationId:guid}")]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> RevokeInvitation(
            Guid hotelId, Guid invitationId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _invitations.RevokeAsync(hotelId, invitationId, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }
    }
}
