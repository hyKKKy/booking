using booking.Common;
using booking.DTOs.Bookings;
using booking.Entities.Enums;

namespace booking.Services.Bookings
{
    public interface IBookingService
    {
        Task<Result<BookingDto>> CreateAsync(Guid userId, CreateBookingDto dto, CancellationToken cancellationToken);

        Task<PagedResult<BookingDto>> GetForUserAsync(Guid userId, PageQuery paging, CancellationToken cancellationToken);

        Task<Result<BookingDto>> GetByIdAsync(Guid id, Actor actor, CancellationToken cancellationToken);

        Task<Result> CancelAsync(Guid id, Actor actor, CancellationToken cancellationToken);

        Task<Result> ConfirmAsync(Guid id, Actor actor, CancellationToken cancellationToken);

        Task<Result> CheckInAsync(Guid id, Guid roomId, Actor actor, CancellationToken cancellationToken);

        Task<Result> CheckOutAsync(Guid id, Actor actor, CancellationToken cancellationToken);

        // The hotel's own view, newest arrivals first. NotFound unless the caller manages the hotel.
        Task<Result<PagedResult<HotelBookingDto>>> GetForHotelAsync(
            Guid hotelId, Status? status, Actor actor, PageQuery paging, CancellationToken cancellationToken);

        // Expires pending bookings past their deadline and returns how many.
        Task<int> ExpireHoldsAsync(CancellationToken cancellationToken);
    }
}
