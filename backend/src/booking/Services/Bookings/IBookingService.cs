using booking.Common;
using booking.DTOs.Bookings;
using booking.Entities;

namespace booking.Services.Bookings
{
    public interface IBookingService
    {
        Task<Result<BookingDto>> CreateAsync(Guid userId, CreateBookingDto dto, CancellationToken cancellationToken);

        Task<PagedResult<BookingDto>> GetForUserAsync(Guid userId, PageQuery paging, CancellationToken cancellationToken);

        Task<Result<BookingDto>> GetByIdAsync(Guid id, Guid userId, bool isAdmin, CancellationToken cancellationToken);

        Task<Result> CancelAsync(Guid id, Guid userId, bool isAdmin, CancellationToken cancellationToken);

        Task<Result> ConfirmAsync(Guid id, CancellationToken cancellationToken);

        // Checks that the room can leave its current type and guards that type against concurrent bookings.
        // The room must be tracked with RoomType loaded; the caller saves the change.
        Task<Result> PrepareRoomRemovalFromTypeAsync(Room room, CancellationToken cancellationToken);
    }
}
