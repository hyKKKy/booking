using booking.Common;
using booking.DTOs.Bookings;

namespace booking.Services.Bookings
{
    public interface IBookingService
    {
        Task<Result<BookingDto>> CreateAsync(Guid userId, CreateBookingDto dto, CancellationToken cancellationToken);

        Task<PagedResult<BookingDto>> GetForUserAsync(Guid userId, PageQuery paging, CancellationToken cancellationToken);

        Task<Result<BookingDto>> GetByIdAsync(Guid id, Guid userId, bool isAdmin, CancellationToken cancellationToken);

        Task<Result> CancelAsync(Guid id, Guid userId, bool isAdmin, CancellationToken cancellationToken);

        Task<Result> ConfirmAsync(Guid id, CancellationToken cancellationToken);

        Task<Result> CheckInAsync(Guid id, Guid roomId, CancellationToken cancellationToken);

        Task<Result> CheckOutAsync(Guid id, CancellationToken cancellationToken);

        // Expires pending bookings past their deadline and returns how many.
        Task<int> ExpireHoldsAsync(CancellationToken cancellationToken);
    }
}
