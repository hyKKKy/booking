using booking.Common;
using booking.DTOs.Prices;

namespace booking.Services.Pricing
{
    // Prices for particular nights; a night without one costs the room type's base price.
    // Bookings keep the total they were made with, so changes here never reprice them.
    public interface IPriceOverrideService
    {
        Task<Result<IReadOnlyList<NightlyPriceDto>>> GetAsync(
            Guid roomTypeId, DateRangeDto range, Actor actor, CancellationToken cancellationToken);

        Task<Result> SetAsync(Guid roomTypeId, SetPricesDto dto, Actor actor, CancellationToken cancellationToken);

        Task<Result> RemoveAsync(Guid roomTypeId, DateRangeDto range, Actor actor, CancellationToken cancellationToken);
    }
}
