using booking.Common;
using booking.DTOs.Rooms;

namespace booking.Services.Rooms
{
    // Changes that alter how many rooms a type has, and therefore its inventory.
    public interface IRoomService
    {
        Task<Result<RoomDto>> CreateAsync(CreateRoomDto dto, Actor actor, CancellationToken cancellationToken);

        Task<Result> UpdateAsync(Guid id, UpdateRoomDto dto, Actor actor, CancellationToken cancellationToken);
    }
}
