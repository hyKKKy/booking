using booking.Common;
using booking.Data;
using booking.Infrastructure;
using booking.Services.Audit;
using booking.Services.Properties;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace booking.Controllers
{
    [ApiController]
    [Authorize]
    public class AuditController(IAuditLog audit, AppDbContext context) : ControllerBase
    {
        // Everything, for the platform's admins.
        [HttpGet("api/audit")]
        [Authorize(Roles = "Admin")]
        [ProducesResponseType<AuditEntryDto[]>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAll(
            [FromQuery] AuditFilter filter, [FromQuery] PageQuery paging, CancellationToken cancellationToken) =>
            this.PagedOk(await audit.GetAsync(filter, paging, cancellationToken));

        // One hotel's trail, for its owners: who confirmed, cancelled or changed what.
        [HttpGet("api/hotels/{hotelId:guid}/audit")]
        [ProducesResponseType<AuditEntryDto[]>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetForHotel(
            Guid hotelId,
            [FromQuery] AuditFilter filter,
            [FromQuery] PageQuery paging,
            CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var allowed = await context.CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return this.ToProblem(allowed.Error!);
            }

            // The route decides the hotel, whatever the query string says.
            return this.PagedOk(await audit.GetAsync(filter with { HotelId = hotelId }, paging, cancellationToken));
        }
    }
}
