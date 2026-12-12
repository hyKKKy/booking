using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using booking.Entities;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.Rooms;
using booking.Services.Rooms;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RoomsController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly IRoomService _roomService;

        public RoomsController(AppDbContext context, IRoomService roomService)
        {
            _context = context;
            _roomService = roomService;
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
        public async Task<IActionResult> CreateRoom(CreateRoomDto dto, CancellationToken cancellationToken)
        {
            var result = await _roomService.CreateAsync(dto, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return CreatedAtAction(nameof(GetRoom), new { id = result.Value!.Id }, result.Value);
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
            var result = await _roomService.UpdateAsync(id, dto, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return NoContent();
        }
    }
}
