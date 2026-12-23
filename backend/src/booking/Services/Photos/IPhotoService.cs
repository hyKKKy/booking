using booking.Common;
using booking.DTOs.Photos;
using booking.Entities.Enums;

namespace booking.Services.Photos
{
    public enum PhotoSize
    {
        Large,
        Thumbnail
    }

    // Public is true when anyone may see the photo, which decides how it may be cached.
    public sealed record PhotoFile(Stream Content, bool Public);

    public interface IPhotoService
    {
        // The public gets approved photos of active hotels; the hotel's team and admins get all of them.
        Task<Result<IReadOnlyList<HotelPhotoDto>>> GetAsync(Guid hotelId, Actor? actor, CancellationToken cancellationToken);

        Task<Result<PhotoFile>> OpenAsync(
            Guid hotelId, Guid photoId, PhotoSize size, Actor? actor, CancellationToken cancellationToken);

        // The file is read only after the caller's right to add it is checked.
        Task<Result<HotelPhotoDto>> AddAsync(
            Guid hotelId, Stream file, int length, Actor actor, CancellationToken cancellationToken);

        Task<Result> ReorderAsync(Guid hotelId, IReadOnlyList<Guid> photoIds, Actor actor, CancellationToken cancellationToken);

        Task<Result> DeleteAsync(Guid hotelId, Guid photoId, Actor actor, CancellationToken cancellationToken);

        Task<PagedResult<ModerationPhotoDto>> GetForModerationAsync(
            PhotoStatus status, PageQuery paging, CancellationToken cancellationToken);

        Task<Result> ModerateAsync(
            Guid hotelId, Guid photoId, bool approve, Guid adminUserId, CancellationToken cancellationToken);
    }
}
