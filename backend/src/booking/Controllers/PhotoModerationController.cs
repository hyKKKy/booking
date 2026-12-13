using booking.Common;
using booking.DTOs.Photos;
using booking.Entities.Enums;
using booking.Services.Photos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/photos")]
    [Authorize(Roles = "Admin")]
    public class PhotoModerationController : ControllerBase
    {
        private readonly IPhotoService _photos;

        public PhotoModerationController(IPhotoService photos)
        {
            _photos = photos;
        }

        [HttpGet]
        [ProducesResponseType<ModerationPhotoDto[]>(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPhotos(
            [FromQuery] PageQuery paging,
            CancellationToken cancellationToken,
            [FromQuery] PhotoStatus status = PhotoStatus.Pending) =>
            this.PagedOk(await _photos.GetForModerationAsync(status, paging, cancellationToken));
    }
}
