using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using booking.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.Hotels;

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
                Description = hotel.Description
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
        public async Task<IActionResult> GetHotels([FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            var page = await _context.Hotels
                .OrderBy(h => h.Name)
                .ThenBy(h => h.Id)
                .ToPagedAsync(paging, cancellationToken);
            return this.PagedOk(new PagedResult<HotelDto>(page.Items.Select(ToDto).ToList(), page.TotalCount));
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetHotel(Guid id)
        {
            var hotel = await _context.Hotels.FindAsync(id);
            if (hotel == null)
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
    }
}
