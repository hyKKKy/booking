using booking.Common;
using booking.Data;
using booking.DTOs.Hotels;
using booking.Entities;
using booking.Entities.Enums;
using booking.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace booking.Controllers
{
    // Saved hotels of the signed-in user. Only hotels the public can see can be saved or listed.
    [ApiController]
    [Route("api/favorites")]
    [Authorize]
    public class FavoritesController(AppDbContext context, TimeProvider time) : ControllerBase
    {
        [HttpGet]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType<HotelDto[]>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> GetAll([FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            // A hotel that was suspended since is left out, not shown to the guest.
            var page = await context.Favorites
                .Where(f => f.UserId == actor.UserId)
                .Join(context.Hotels.Where(h => h.Status == HotelStatus.Active), f => f.HotelId, h => h.Id, (f, h) => new { f.CreatedAt, Hotel = h })
                .OrderByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Hotel.Id)
                .Select(x => new HotelDto
                {
                    Id = x.Hotel.Id,
                    Name = x.Hotel.Name,
                    Address = x.Hotel.Address,
                    City = x.Hotel.City,
                    Description = x.Hotel.Description,
                    Status = x.Hotel.Status
                })
                .ToPagedAsync(paging, cancellationToken);
            return this.PagedOk(page);
        }

        [HttpGet("{hotelId:guid}")]
        [EnableRateLimiting(RateLimitPolicies.BookingRead)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> IsFavorite(Guid hotelId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            bool saved = await context.Favorites.AnyAsync(f => f.UserId == actor.UserId && f.HotelId == hotelId, cancellationToken);
            return saved ? NoContent() : NotFound();
        }

        // Saving twice is the same as saving once.
        [HttpPut("{hotelId:guid}")]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Add(Guid hotelId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            if (!await context.Hotels.AnyAsync(h => h.Id == hotelId && h.Status == HotelStatus.Active, cancellationToken))
            {
                return NotFound();
            }

            // The user's row is locked, so parallel requests cannot pass the limit together.
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Users" WHERE "Id" = {actor.UserId} FOR NO KEY UPDATE""", cancellationToken);
            if (await context.Favorites.AnyAsync(f => f.UserId == actor.UserId && f.HotelId == hotelId, cancellationToken))
            {
                return NoContent();
            }

            if (await context.Favorites.CountAsync(f => f.UserId == actor.UserId, cancellationToken) >= FavoriteLimits.PerUserMax)
            {
                return Problem(
                    detail: $"You can save at most {FavoriteLimits.PerUserMax} properties.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            context.Favorites.Add(new Favorite { UserId = actor.UserId, HotelId = hotelId, CreatedAt = time.GetUtcNow() });
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }

        [HttpDelete("{hotelId:guid}")]
        [EnableRateLimiting(RateLimitPolicies.BookingWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Remove(Guid hotelId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            await context.Favorites
                .Where(f => f.UserId == actor.UserId && f.HotelId == hotelId)
                .ExecuteDeleteAsync(cancellationToken);
            return NoContent();
        }
    }
}
