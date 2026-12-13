using booking.DTOs.Invitations;
using booking.Infrastructure;
using booking.Services.Properties;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    // The invited person's side.
    [ApiController]
    [Route("api/invitations")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
    public class InvitationsController : ControllerBase
    {
        private readonly IInvitationService _invitations;

        public InvitationsController(IInvitationService invitations)
        {
            _invitations = invitations;
        }

        // Reads only; a POST so that the token travels in the body.
        [HttpPost("preview")]
        [ProducesResponseType<InvitationPreviewDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Preview(InvitationTokenDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _invitations.PreviewAsync(dto.Token, actor.UserId, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpPost("accept")]
        [ProducesResponseType<AcceptedInvitationDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Accept(InvitationTokenDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _invitations.AcceptAsync(dto.Token, actor.UserId, cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }
    }
}
