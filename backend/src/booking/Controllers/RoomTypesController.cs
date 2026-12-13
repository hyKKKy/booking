using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using booking.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.RoomTypes;
using booking.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RoomTypesController : ControllerBase
    {

        private readonly AppDbContext _context;

        public RoomTypesController(AppDbContext context)
        {
            _context = context;
        }

        private static RoomTypeDto ToDto(RoomType roomType)
        {
            return new RoomTypeDto
            {
                Id = roomType.Id,
                Name = roomType.Name,
                Capacity = roomType.Capacity,
                BasePrice = roomType.BasePrice,
                Description = roomType.Description,
                HotelId = roomType.HotelId
            };
        }

        private IQueryable<RoomType> VisibleRoomTypes() => _context.RoomTypes.VisibleTo(_context, this.GetActor());

        [HttpGet]
        [ProducesResponseType<RoomTypeDto[]>(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetRoomTypes([FromQuery] Guid? hotelId, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            IQueryable<RoomType> query = VisibleRoomTypes();

            if (hotelId.HasValue)
            {
                query = query.Where(rt => rt.HotelId == hotelId.Value);
            }

            var roomTypes = await query
                .OrderBy(rt => rt.Name)
                .ThenBy(rt => rt.Id)
                .Select(rt => new RoomTypeDto
                {
                    Id = rt.Id,
                    Name = rt.Name,
                    Capacity = rt.Capacity,
                    BasePrice = rt.BasePrice,
                    Description = rt.Description,
                    HotelId = rt.HotelId
                })
                .ToPagedAsync(paging, cancellationToken);

            return this.PagedOk(roomTypes);
        }


        [HttpGet("{id:guid}")]
        [ProducesResponseType<RoomTypeDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetRoomType(Guid id)
        {
            var roomType = await VisibleRoomTypes().FirstOrDefaultAsync(rt => rt.Id == id);
            if (roomType == null)
            {
                return NotFound();
            }
            var roomTypeDto = ToDto(roomType);
            return Ok(roomTypeDto);
        }

        [HttpPost]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType<RoomTypeDto>(StatusCodes.Status201Created)]
        public async Task<IActionResult> CreateRoomType(CreateRoomTypeDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            bool canManage = await _context.Hotels.AnyAsync(h => h.Id == dto.HotelId, cancellationToken)
                && await _context.CanManageAsync(dto.HotelId, actor, cancellationToken);
            if (!canManage)
            {
                return NotFound($"Hotel with ID {dto.HotelId} not found.");
            }

            bool isDuplicateName = await _context.RoomTypes
                .AnyAsync(rt => rt.HotelId == dto.HotelId && rt.Name == dto.Name);
            if (isDuplicateName)
            {
                return Conflict($"A room type with the name '{dto.Name}' already exists for this hotel.");
            }
            RoomType roomType = new RoomType
            {
                Name = dto.Name,
                Capacity = dto.Capacity,
                BasePrice = dto.BasePrice,
                Description = dto.Description,
                HotelId = dto.HotelId
            };
            _context.RoomTypes.Add(roomType);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                return Conflict($"A room type with the name '{dto.Name}' already exists for this hotel.");
            }
            var roomTypeDto = ToDto(roomType);
            return CreatedAtAction(nameof(GetRoomType), new { id = roomType.Id }, roomTypeDto);
        }

        [HttpPut("{id:guid}")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        public async Task<IActionResult> UpdateRoomType(Guid id, UpdateRoomTypeDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var roomType = await _context.RoomTypes.FindAsync([id], cancellationToken);
            if (roomType == null || !await _context.CanManageAsync(roomType.HotelId, actor, cancellationToken))
            {
                return NotFound();
            }
            bool isDuplicateName = await _context.RoomTypes
                .AnyAsync(rt => rt.HotelId == roomType.HotelId && rt.Name == dto.Name && rt.Id != id);
            if (isDuplicateName)
            {
                return Conflict($"A room type with the name '{dto.Name}' already exists for this hotel.");
            }
            roomType.Name = dto.Name;
            roomType.Capacity = dto.Capacity;
            roomType.BasePrice = dto.BasePrice;
            roomType.Description = dto.Description;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another edit of the same room type was saved first.
                return Conflict("The room type was changed by another request. Please try again.");
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                return Conflict($"A room type with the name '{dto.Name}' already exists for this hotel.");
            }
            return NoContent();
        }
    }
}
