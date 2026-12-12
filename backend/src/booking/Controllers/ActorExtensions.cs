using System.Security.Claims;
using booking.Common;
using Microsoft.AspNetCore.Mvc;

namespace booking.Controllers
{
    public static class ActorExtensions
    {
        // Null for an anonymous request. The id comes only from the token, never from the request.
        public static Actor? GetActor(this ControllerBase controller) =>
            Guid.TryParse(controller.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                ? new Actor(userId, controller.User.IsInRole("Admin"))
                : null;
    }
}
