using booking.Common;
using booking.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using booking.Entities;
using Microsoft.EntityFrameworkCore;
using booking.DTOs.Rooms;
using booking.Services.Rooms;
using booking.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;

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
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        public async Task<IActionResult> CreateRoom(CreateRoomDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _roomService.CreateAsync(dto, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return CreatedAtAction(nameof(GetRoom), new { id = result.Value!.Id }, result.Value);
        }

        [HttpGet]
        [Authorize]
        [ProducesResponseType<RoomDto[]>(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetRooms(
            [FromQuery] Guid? hotelId, [FromQuery] Guid? roomTypeId, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            IQueryable<Room> query = _context.Rooms.ManagedBy(_context, actor);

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
        [Authorize]
        public async Task<IActionResult> GetRoom(Guid id)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var room = await _context.Rooms.ManagedBy(_context, actor).FirstOrDefaultAsync(r => r.Id == id);
            if (room == null)
            {
                return NotFound();
            }
            return Ok(ToDto(room));
        }

        [HttpPut("{id:guid}")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        public async Task<IActionResult> UpdateRoom(Guid id, UpdateRoomDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _roomService.UpdateAsync(id, dto, actor, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            return NoContent();
        }
    }
}
