using booking.Common;
using booking.DTOs.Photos;
using booking.Infrastructure;
using booking.Services.Photos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/hotels/{hotelId:guid}/photos")]
    public class HotelPhotosController : ControllerBase
    {
        // How long a browser may keep a public photo. Short, so that a photo taken down disappears.
        private const string PublicCache = "public, max-age=300";

        private readonly IPhotoService _photos;

        public HotelPhotosController(IPhotoService photos)
        {
            _photos = photos;
        }

        [HttpGet]
        [ProducesResponseType<IReadOnlyList<HotelPhotoDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPhotos(Guid hotelId, CancellationToken cancellationToken)
        {
            var result = await _photos.GetAsync(hotelId, this.GetActor(), cancellationToken);
            return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
        }

        [HttpGet("{photoId:guid}/large")]
        [EnableRateLimiting(RateLimitPolicies.Media)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public Task<IActionResult> GetLarge(Guid hotelId, Guid photoId, CancellationToken cancellationToken) =>
            FileAsync(hotelId, photoId, PhotoSize.Large, cancellationToken);

        [HttpGet("{photoId:guid}/thumbnail")]
        [EnableRateLimiting(RateLimitPolicies.Media)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public Task<IActionResult> GetThumbnail(Guid hotelId, Guid photoId, CancellationToken cancellationToken) =>
            FileAsync(hotelId, photoId, PhotoSize.Thumbnail, cancellationToken);

        [HttpPost]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [RequestSizeLimit(PhotoLimits.RequestMaxBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = PhotoLimits.RequestMaxBytes)]
        [ProducesResponseType<HotelPhotoDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> AddPhoto(Guid hotelId, IFormFile file, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            if (file.Length > PhotoLimits.FileMaxBytes)
            {
                return Problem(
                    detail: $"The file must not be larger than {PhotoLimits.FileMaxBytes / (1024 * 1024)} MB.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            await using var content = file.OpenReadStream();
            var result = await _photos.AddAsync(hotelId, content, (int)file.Length, actor, cancellationToken);
            return result.IsSuccess
                ? CreatedAtAction(nameof(GetPhotos), new { hotelId }, result.Value)
                : this.ToProblem(result.Error!);
        }

        [HttpPut("order")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Reorder(Guid hotelId, ReorderPhotosDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _photos.ReorderAsync(hotelId, dto.PhotoIds, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        [HttpDelete("{photoId:guid}")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.PartnerWrite)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeletePhoto(Guid hotelId, Guid photoId, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _photos.DeleteAsync(hotelId, photoId, actor, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        [HttpPost("{photoId:guid}/approve")]
        [Authorize(Roles = "Admin")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Approve(Guid hotelId, Guid photoId, CancellationToken cancellationToken) =>
            ModerateAsync(hotelId, photoId, approve: true, cancellationToken);

        [HttpPost("{photoId:guid}/reject")]
        [Authorize(Roles = "Admin")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public Task<IActionResult> Reject(Guid hotelId, Guid photoId, CancellationToken cancellationToken) =>
            ModerateAsync(hotelId, photoId, approve: false, cancellationToken);

        private async Task<IActionResult> ModerateAsync(
            Guid hotelId, Guid photoId, bool approve, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _photos.ModerateAsync(hotelId, photoId, approve, actor.UserId, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        private async Task<IActionResult> FileAsync(
            Guid hotelId, Guid photoId, PhotoSize size, CancellationToken cancellationToken)
        {
            var result = await _photos.OpenAsync(hotelId, photoId, size, this.GetActor(), cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            Response.Headers.CacheControl = result.Value!.Public ? PublicCache : "private, no-store";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(result.Value.Content, ImageProcessor.ContentType);
        }
    }
}
