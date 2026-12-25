using booking.Common;
using booking.Data;
using booking.DTOs.Photos;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Audit;
using booking.Services.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace booking.Services.Photos
{
    public class PhotoService : IPhotoService
    {
        private readonly AppDbContext _context;
        private readonly IFileStorage _storage;
        private readonly ImageProcessor _processor;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<PhotoService> _logger;
        private readonly IAuditLog _audit;

        public PhotoService(
            AppDbContext context,
            IFileStorage storage,
            ImageProcessor processor,
            TimeProvider timeProvider,
            ILogger<PhotoService> logger,
            IAuditLog audit)
        {
            _audit = audit;
            _context = context;
            _storage = storage;
            _processor = processor;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public async Task<Result<IReadOnlyList<HotelPhotoDto>>> GetAsync(
            Guid hotelId, Actor? actor, CancellationToken cancellationToken)
        {
            var status = await _context.Hotels
                .Where(h => h.Id == hotelId)
                .Select(h => (HotelStatus?)h.Status)
                .FirstOrDefaultAsync(cancellationToken);
            bool manages = actor != null && await _context.CanManageAsync(hotelId, actor, cancellationToken);
            if (status == null || (status != HotelStatus.Active && !manages))
            {
                return Result<IReadOnlyList<HotelPhotoDto>>.Failure(ErrorType.NotFound, "Hotel not found.");
            }

            var photos = await _context.HotelPhotos
                .Where(p => p.HotelId == hotelId && (manages || p.Status == PhotoStatus.Approved))
                .OrderBy(p => p.Position)
                .ThenBy(p => p.Id)
                .Select(p => new HotelPhotoDto
                {
                    Id = p.Id,
                    HotelId = p.HotelId,
                    Status = p.Status,
                    Width = p.Width,
                    Height = p.Height
                })
                .ToListAsync(cancellationToken);
            return Result<IReadOnlyList<HotelPhotoDto>>.Success(photos);
        }

        public async Task<Result<PhotoFile>> OpenAsync(
            Guid hotelId, Guid photoId, PhotoSize size, Actor? actor, CancellationToken cancellationToken)
        {
            var photo = await _context.HotelPhotos
                .Where(p => p.Id == photoId && p.HotelId == hotelId)
                .Select(p => new { p.Status, HotelStatus = p.Hotel.Status })
                .FirstOrDefaultAsync(cancellationToken);
            if (photo == null)
            {
                return PhotoNotFound<PhotoFile>();
            }

            bool isPublic = photo.Status == PhotoStatus.Approved && photo.HotelStatus == HotelStatus.Active;
            if (!isPublic && (actor == null || !await _context.CanManageAsync(hotelId, actor, cancellationToken)))
            {
                return PhotoNotFound<PhotoFile>();
            }

            var content = await _storage.OpenReadAsync(Key(hotelId, photoId, size), cancellationToken);
            if (content == null)
            {
                _logger.LogError("The file of photo {PhotoId} is missing in storage.", photoId);
                return PhotoNotFound<PhotoFile>();
            }

            return Result<PhotoFile>.Success(new PhotoFile(content, isPublic));
        }

        public async Task<Result<HotelPhotoDto>> AddAsync(
            Guid hotelId, Stream file, int length, Actor actor, CancellationToken cancellationToken)
        {
            if (!await CanChangeAsync(hotelId, actor, cancellationToken))
            {
                return Result<HotelPhotoDto>.Failure(ErrorType.NotFound, "Hotel not found.");
            }

            // Checked again under the lock; this one only saves the work of processing the image.
            if (await CountAsync(hotelId, cancellationToken) >= PhotoLimits.PerHotelMax)
            {
                return TooMany();
            }

            var processed = await _processor.ProcessAsync(file, length, cancellationToken);
            if (!processed.IsSuccess)
            {
                return Result<HotelPhotoDto>.Failure(processed.Error!.Type, processed.Error.Message);
            }

            var photo = new HotelPhoto
            {
                Id = Guid.CreateVersion7(),
                HotelId = hotelId,
                // An admin is the reviewer, so their own uploads need none.
                Status = actor.IsAdmin ? PhotoStatus.Approved : PhotoStatus.Pending,
                Width = processed.Value!.Width,
                Height = processed.Value.Height,
                CreatedAt = _timeProvider.GetUtcNow()
            };

            // Files first: a row without its files would be a broken picture on the site, while files
            // without a row are only wasted space.
            bool saved = false;
            try
            {
                await _storage.PutAsync(
                    Key(hotelId, photo.Id, PhotoSize.Large), processed.Value.Large, ImageProcessor.ContentType, cancellationToken);
                await _storage.PutAsync(
                    Key(hotelId, photo.Id, PhotoSize.Thumbnail), processed.Value.Thumbnail, ImageProcessor.ContentType, cancellationToken);

                await using var transaction = await LockHotelAsync(hotelId, cancellationToken);
                if (await CountAsync(hotelId, cancellationToken) >= PhotoLimits.PerHotelMax)
                {
                    return TooMany();
                }

                var last = await _context.HotelPhotos
                    .Where(p => p.HotelId == hotelId)
                    .MaxAsync(p => (int?)p.Position, cancellationToken);
                photo.Position = (last ?? -1) + 1;
                _context.HotelPhotos.Add(photo);
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                saved = true;
            }
            finally
            {
                if (!saved)
                {
                    await DeleteFilesAsync(hotelId, photo.Id);
                }
            }

            return Result<HotelPhotoDto>.Success(new HotelPhotoDto
            {
                Id = photo.Id,
                HotelId = hotelId,
                Status = photo.Status,
                Width = photo.Width,
                Height = photo.Height
            });
        }

        public async Task<Result> ReorderAsync(
            Guid hotelId, IReadOnlyList<Guid> photoIds, Actor actor, CancellationToken cancellationToken)
        {
            if (!await CanChangeAsync(hotelId, actor, cancellationToken))
            {
                return Result.Failure(ErrorType.NotFound, "Hotel not found.");
            }

            await using var transaction = await LockHotelAsync(hotelId, cancellationToken);
            var photos = await _context.HotelPhotos
                .Where(p => p.HotelId == hotelId)
                .ToDictionaryAsync(p => p.Id, cancellationToken);
            if (photoIds.Count != photos.Count || photoIds.Distinct().Count() != photoIds.Count
                || !photoIds.All(photos.ContainsKey))
            {
                return Changed();
            }

            for (int position = 0; position < photoIds.Count; position++)
            {
                photos[photoIds[position]].Position = position;
            }

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Changed();
            }

            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<Result> DeleteAsync(
            Guid hotelId, Guid photoId, Actor actor, CancellationToken cancellationToken)
        {
            if (!await CanChangeAsync(hotelId, actor, cancellationToken))
            {
                return Result.Failure(ErrorType.NotFound, "Photo not found.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            int deleted = await _context.HotelPhotos
                .Where(p => p.Id == photoId && p.HotelId == hotelId)
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted == 0)
            {
                return Result.Failure(ErrorType.NotFound, "Photo not found.");
            }

            _audit.Record(actor.UserId, AuditActions.PhotoDeleted, AuditTargets.Photo, photoId, hotelId);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await DeleteFilesAsync(hotelId, photoId);
            return Result.Success();
        }

        public async Task<PagedResult<ModerationPhotoDto>> GetForModerationAsync(
            PhotoStatus status, PageQuery paging, CancellationToken cancellationToken) =>
            await _context.HotelPhotos
                .Where(p => p.Status == status)
                .OrderBy(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .Select(p => new ModerationPhotoDto
                {
                    Id = p.Id,
                    HotelId = p.HotelId,
                    Status = p.Status,
                    Width = p.Width,
                    Height = p.Height,
                    HotelName = p.Hotel.Name,
                    City = p.Hotel.City
                })
                .ToPagedAsync(paging, cancellationToken);

        public async Task<Result> ModerateAsync(
            Guid hotelId, Guid photoId, bool approve, Guid adminUserId, CancellationToken cancellationToken)
        {
            var photo = await _context.HotelPhotos
                .FirstOrDefaultAsync(p => p.Id == photoId && p.HotelId == hotelId, cancellationToken);
            if (photo == null)
            {
                return Result.Failure(ErrorType.NotFound, "Photo not found.");
            }

            var decided = approve ? photo.Approve() : photo.Reject();
            if (!decided.IsSuccess)
            {
                return decided;
            }

            _audit.Record(
                adminUserId,
                approve ? AuditActions.PhotoApproved : AuditActions.PhotoRejected,
                AuditTargets.Photo,
                photoId,
                hotelId);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Deleted by the hotel, or changed by another request.
                return await _context.HotelPhotos.AnyAsync(p => p.Id == photoId, cancellationToken)
                    ? Result.Failure(ErrorType.Conflict, "The photo was changed in the meantime.")
                    : Result.Failure(ErrorType.NotFound, "Photo not found.");
            }

            return Result.Success();
        }

        private static string Key(Guid hotelId, Guid photoId, PhotoSize size) =>
            $"hotels/{hotelId:N}/{photoId:N}/{(size == PhotoSize.Large ? "large" : "thumbnail")}.webp";

        private async Task<bool> CanChangeAsync(Guid hotelId, Actor actor, CancellationToken cancellationToken) =>
            await _context.CanManageAsync(hotelId, actor, cancellationToken)
            && await _context.Hotels.AnyAsync(h => h.Id == hotelId, cancellationToken);

        private Task<int> CountAsync(Guid hotelId, CancellationToken cancellationToken) =>
            _context.HotelPhotos.CountAsync(p => p.HotelId == hotelId, cancellationToken);

        // Changes to one hotel's photos happen one at a time, so parallel uploads cannot pass the limit.
        private async Task<IDbContextTransaction> LockHotelAsync(Guid hotelId, CancellationToken cancellationToken)
        {
            var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await _context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Hotels" WHERE "Id" = {hotelId} FOR NO KEY UPDATE""", cancellationToken);
            return transaction;
        }

        // Not cancellable: the row is already gone or was never written, so this is the only chance.
        // A failure leaves unused files behind and must not fail the request.
        private async Task DeleteFilesAsync(Guid hotelId, Guid photoId)
        {
            foreach (var size in Enum.GetValues<PhotoSize>())
            {
                try
                {
                    await _storage.DeleteAsync(Key(hotelId, photoId, size), CancellationToken.None);
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Could not delete the file {Key}.", Key(hotelId, photoId, size));
                }
            }
        }

        private static Result<T> PhotoNotFound<T>() => Result<T>.Failure(ErrorType.NotFound, "Photo not found.");

        private static Result Changed() =>
            Result.Failure(ErrorType.Conflict, "The list of photos has changed. Reload and try again.");

        private static Result<HotelPhotoDto> TooMany() => Result<HotelPhotoDto>.Failure(
            ErrorType.Conflict, $"A hotel can have at most {PhotoLimits.PerHotelMax} photos.");
    }
}
