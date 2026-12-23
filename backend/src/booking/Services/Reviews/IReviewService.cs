using booking.Common;
using booking.DTOs.Reviews;

namespace booking.Services.Reviews
{
    public interface IReviewService
    {
        Task<Result<ReviewDto>> CreateAsync(Guid bookingId, Guid userId, CreateReviewDto dto, CancellationToken cancellationToken);

        // The guest's own review of a booking; NotFound when there is none or the booking is not theirs.
        Task<Result<ReviewDto>> GetForBookingAsync(Guid bookingId, Guid userId, CancellationToken cancellationToken);

        // Visible reviews, newest first. NotFound unless the hotel is public or the caller manages it.
        Task<Result<PagedResult<ReviewDto>>> GetForHotelAsync(
            Guid hotelId, Actor? actor, PageQuery paging, CancellationToken cancellationToken);

        Task<Result<ReviewSummaryDto>> GetSummaryAsync(Guid hotelId, Actor? actor, CancellationToken cancellationToken);

        Task<Result> SetHiddenAsync(Guid reviewId, bool hidden, Actor admin, CancellationToken cancellationToken);
    }
}
