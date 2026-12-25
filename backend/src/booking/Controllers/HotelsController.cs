using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using booking.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.Hotels;
using booking.Entities.Enums;
using booking.Domain;
using booking.Infrastructure;
using booking.Services.Audit;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HotelsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAuditLog _audit;

        public HotelsController(AppDbContext context, IAuditLog audit)
        {
            _context = context;
            _audit = audit;
        }

        private static HotelDto ToDto(Hotel hotel)
        {
            return new HotelDto
            {
                Id = hotel.Id,
                Name = hotel.Name,
                Address = hotel.Address,
                City = hotel.City,
                Description = hotel.Description,
                TimeZoneId = hotel.TimeZoneId,
                Status = hotel.Status
            };
        }

        [HttpPost]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType<HotelDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> CreateHotel(CreateHotelDto dto)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            Hotel hotel = new Hotel
            {
                Name = dto.Name,
                Address = dto.Address,
                City = dto.City,
                Description = dto.Description,
                TimeZoneId = dto.TimeZoneId ?? HotelTimeZone.Default,
                CreatedByUserId = actor.UserId
            };

            // One transaction with the partner's row locked, so parallel requests cannot pass the limit together.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            if (!actor.IsAdmin)
            {
                if (!await _context.IsEmailConfirmedAsync(actor.UserId, HttpContext.RequestAborted))
                {
                    var refusal = new Error(ErrorType.Forbidden, EmailNotConfirmed.Message, EmailNotConfirmed.Details);
                    return this.ToProblem(refusal);
                }

                await _context.Database.ExecuteSqlAsync(
                    $"""SELECT 1 FROM "Users" WHERE "Id" = {actor.UserId} FOR NO KEY UPDATE""");
                int pending = await _context.Hotels.CountAsync(h =>
                    h.CreatedByUserId == actor.UserId && h.Status == HotelStatus.PendingReview);
                if (pending >= HotelLimits.PendingPerOwnerMax)
                {
                    return Problem(
                        detail: $"You already have {HotelLimits.PendingPerOwnerMax} hotels waiting for review.",
                        statusCode: StatusCodes.Status409Conflict);
                }
            }

            _context.Hotels.Add(hotel);
            // A partner's hotel waits for review and belongs to them; an admin's is published at once.
            if (!actor.IsAdmin)
            {
                hotel.Status = HotelStatus.PendingReview;
                _context.HotelMembers.Add(new HotelMember { Hotel = hotel, UserId = actor.UserId, Role = MemberRole.Owner });
            }

            _audit.Record(actor.UserId, AuditActions.HotelCreated, AuditTargets.Hotel, hotel.Id, hotel.Id);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var hotelDto = ToDto(hotel);

            return CreatedAtAction(nameof(GetHotel), new { id = hotel.Id }, hotelDto);
        }

        [HttpGet]
        [ProducesResponseType<HotelDto[]>(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetHotels(
            [FromQuery] HotelStatus? status, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            IQueryable<Hotel> query = _context.Hotels;
            if (!User.IsInRole("Admin"))
            {
                query = query.Where(h => h.Status == HotelStatus.Active);
            }

            // For an admin's moderation queue; for others it only narrows the active hotels.
            if (status.HasValue)
            {
                query = query.Where(h => h.Status == status.Value);
            }

            var page = await query
                .OrderBy(h => h.Name)
                .ThenBy(h => h.Id)
                .ToPagedAsync(paging, cancellationToken);
            return this.PagedOk(new PagedResult<HotelDto>(page.Items.Select(ToDto).ToList(), page.TotalCount));
        }

        [HttpGet("my")]
        [Authorize]
        [ProducesResponseType<HotelDto[]>(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMyHotels([FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            // Memberships only, also for an admin: this is "mine", not "everything I may touch".
            var page = await _context.Hotels
                .ManagedBy(_context, actor with { IsAdmin = false })
                .OrderBy(h => h.Name)
                .ThenBy(h => h.Id)
                .ToPagedAsync(paging, cancellationToken);
            return this.PagedOk(new PagedResult<HotelDto>(page.Items.Select(ToDto).ToList(), page.TotalCount));
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType<HotelDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetHotel(Guid id, CancellationToken cancellationToken)
        {
            var hotel = await _context.Hotels.FindAsync([id], cancellationToken);
            var actor = this.GetActor();
            if (hotel == null || (hotel.Status != HotelStatus.Active
                && (actor == null || !await _context.CanManageAsync(id, actor, cancellationToken))))
            {
                return NotFound();
            }
            var hotelDto = ToDto(hotel);
            return Ok(hotelDto);
        }

        [HttpPut("{id:guid}")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        public async Task<IActionResult> UpdateHotel(Guid id, UpdateHotelDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var hotel = await _context.Hotels.FindAsync([id], cancellationToken);
            if (hotel == null || !await _context.CanManageAsync(id, actor, cancellationToken))
            {
                return NotFound();
            }
            // What the public reads after the review: name, place and description. A partner changing any of it
            // sends the hotel back to review; an admin's change is the review.
            var changed = new List<string>();
            if (hotel.Name != dto.Name) changed.Add("name");
            if (hotel.Address != dto.Address) changed.Add("address");
            if (hotel.City != dto.City) changed.Add("city");
            if (hotel.Description != dto.Description) changed.Add("description");
            bool returned = false;
            if (!actor.IsAdmin && changed.Count > 0)
            {
                returned = hotel.Status == HotelStatus.Active;
                hotel.ReturnToReview();
            }

            hotel.Name = dto.Name;
            hotel.Address = dto.Address;
            hotel.City = dto.City;
            hotel.Description = dto.Description;
            // Not shown to the public as text, so it does not send the hotel back to review.
            if (dto.TimeZoneId != null && dto.TimeZoneId != hotel.TimeZoneId)
            {
                hotel.TimeZoneId = dto.TimeZoneId;
                changed.Add("time_zone");
            }

            if (changed.Count > 0)
            {
                // Field names only: what was typed may be personal.
                _audit.Record(
                    actor.UserId, AuditActions.HotelUpdated, AuditTargets.Hotel, hotel.Id, hotel.Id, string.Join(",", changed));
            }

            if (returned)
            {
                _audit.Record(actor.UserId, AuditActions.HotelReturnedToReview, AuditTargets.Hotel, hotel.Id, hotel.Id);
            }

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPost("{id:guid}/approve")]
        [Authorize(Roles = "Admin")]
        public Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken) =>
            ModerateAsync(id, AuditActions.HotelApproved, hotel => hotel.Approve(), cancellationToken);

        [HttpPost("{id:guid}/suspend")]
        [Authorize(Roles = "Admin")]
        public Task<IActionResult> Suspend(Guid id, CancellationToken cancellationToken) =>
            ModerateAsync(id, AuditActions.HotelSuspended, hotel => hotel.Suspend(), cancellationToken);

        private async Task<IActionResult> ModerateAsync(
            Guid id, string action, Func<Hotel, Result> decide, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var hotel = await _context.Hotels.FindAsync([id], cancellationToken);
            if (hotel == null)
            {
                return NotFound();
            }

            var decided = decide(hotel);
            if (!decided.IsSuccess)
            {
                return this.ToProblem(decided.Error!);
            }

            _audit.Record(actor.UserId, action, AuditTargets.Hotel, hotel.Id, hotel.Id);
            await _context.SaveChangesAsync(cancellationToken);
            return NoContent();
        }
    }
}
