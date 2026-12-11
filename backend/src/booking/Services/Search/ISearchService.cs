using booking.Common;
using booking.DTOs.Search;

namespace booking.Services.Search
{
    public interface ISearchService
    {
        Task<Result<IReadOnlyList<RoomTypeSearchResultDto>>> SearchRoomTypesAsync(
            SearchRoomTypesQuery query,
            CancellationToken cancellationToken);
    }
}
