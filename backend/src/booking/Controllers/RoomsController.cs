using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using booking.Entities;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.Rooms;
using booking.Services.Bookings;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RoomsController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly IBookingService _bookingService;

        public RoomsController(AppDbContext context, IBookingService bookingService)
        {
            _context = context;
            _bookingService = bookingService;
        }

        private static RoomDto ToDto(Room room)
        {
            return new RoomDto
            {
                Id = room.Id,
                Number = room.Number,
                RoomTypeId = room.RoomTypeId
            };
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateRoom(CreateRoomDto dto)
        {
            var roomType = await _context.RoomTypes.FindAsync(dto.RoomTypeId);
            if (roomType == null)
            {
                return NotFound($"RoomType with ID {dto.RoomTypeId} not found.");
            }

            bool roomExists = await _context.Rooms
                .AnyAsync(r => r.Number == dto.Number && r.RoomType.HotelId == roomType.HotelId);
            if (roomExists)
            {
                return Conflict($"A room with the number '{dto.Number}' already exists in this hotel.");
            }

            Room room = new Room
            {
                Number = dto.Number,
                RoomTypeId = dto.RoomTypeId
            };
            _context.Rooms.Add(room);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetRoom), new { id = room.Id }, ToDto(room));
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetRooms(
            [FromQuery] Guid? hotelId, [FromQuery] Guid? roomTypeId, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            IQueryable<Room> query = _context.Rooms;

            if (hotelId.HasValue)
            {
                query = query.Where(r => r.RoomType.HotelId == hotelId.Value);
            }

            if (roomTypeId.HasValue)
            {
                query = query.Where(r => r.RoomTypeId == roomTypeId.Value);
            }

            var rooms = await query
                .OrderBy(r => r.Number)
                .ThenBy(r => r.Id)
                .Select(r => new RoomDto
                {
                    Id = r.Id,
                    Number = r.Number,
                    RoomTypeId = r.RoomTypeId
                })
                .ToPagedAsync(paging, cancellationToken);

            return this.PagedOk(rooms);
        }

        [HttpGet("{id:guid}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetRoom(Guid id)
        {
            var room = await _context.Rooms.FindAsync(id);
            if (room == null)
            {
                return NotFound();
            }
            return Ok(ToDto(room));
        }

        [HttpPut("{id:guid}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateRoom(Guid id, UpdateRoomDto dto, CancellationToken cancellationToken)
        {
            var room = await _context.Rooms
                .Include(r => r.RoomType)
                .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (room == null)
            {
                return NotFound();
            }

            var roomType = await _context.RoomTypes.FindAsync([dto.RoomTypeId], cancellationToken);
            if (roomType == null)
            {
                return NotFound($"RoomType with ID {dto.RoomTypeId} not found.");
            }

            if (roomType.HotelId != room.RoomType.HotelId)
            {
                return BadRequest("Room type belongs to a different hotel.");
            }

            bool roomExists = await _context.Rooms.AnyAsync(r => r.Id != id && r.Number == dto.Number && r.RoomType.HotelId == roomType.HotelId, cancellationToken);
            if (roomExists)
            {
                return Conflict($"A room with the number '{dto.Number}' already exists in this hotel.");
            }
            if (dto.RoomTypeId != room.RoomTypeId)
            {
                var removal = await _bookingService.PrepareRoomRemovalFromTypeAsync(room, cancellationToken);
                if (!removal.IsSuccess)
                {
                    return this.ToProblem(removal.Error!);
                }
            }

            room.Number = dto.Number;
            room.RoomTypeId = dto.RoomTypeId;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict("The room type was changed by another request. Please try again.");
            }
            return NoContent();
        }

    }
}
