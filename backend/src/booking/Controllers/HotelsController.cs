using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using booking.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.Hotels;
using booking.Entities.Enums;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HotelsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public HotelsController(AppDbContext context)
        {
            _context = context;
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
                Status = hotel.Status
            };
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateHotel(CreateHotelDto dto)
        {
            Hotel hotel = new Hotel
            {
                Name = dto.Name,
                Address = dto.Address,
                City = dto.City,
                Description = dto.Description
            };

            _context.Hotels.Add(hotel);
            await _context.SaveChangesAsync();

            var hotelDto = ToDto(hotel);

            return CreatedAtAction(nameof(GetHotel), new { id = hotel.Id }, hotelDto);
        }

        [HttpGet]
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

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetHotel(Guid id)
        {
            var hotel = await _context.Hotels.FindAsync(id);
            if (hotel == null || (hotel.Status != HotelStatus.Active && !User.IsInRole("Admin")))
            {
                return NotFound();
            }
            var hotelDto = ToDto(hotel);
            return Ok(hotelDto);
        }

        [HttpPut("{id:guid}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateHotel(Guid id, UpdateHotelDto dto)
        {
            var hotel = await _context.Hotels.FindAsync(id);
            if (hotel == null)
            {
                return NotFound();
            }
            hotel.Name = dto.Name;
            hotel.Address = dto.Address;
            hotel.City = dto.City;
            hotel.Description = dto.Description;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPost("{id:guid}/approve")]
        [Authorize(Roles = "Admin")]
        public Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken) =>
            ModerateAsync(id, hotel => hotel.Approve(), cancellationToken);

        [HttpPost("{id:guid}/suspend")]
        [Authorize(Roles = "Admin")]
        public Task<IActionResult> Suspend(Guid id, CancellationToken cancellationToken) =>
            ModerateAsync(id, hotel => hotel.Suspend(), cancellationToken);

        private async Task<IActionResult> ModerateAsync(
            Guid id, Func<Hotel, Result> decide, CancellationToken cancellationToken)
        {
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

            await _context.SaveChangesAsync(cancellationToken);
            return NoContent();
        }
    }
}
