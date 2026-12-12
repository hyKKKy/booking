using booking.Common;
using Microsoft.AspNetCore.Mvc;

namespace booking.Controllers
{
    public static class ResultExtensions
    {
        public static ObjectResult ToProblem(this ControllerBase controller, Error error)
        {
            int statusCode = error.Type switch
            {
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.Forbidden => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status500InternalServerError
            };

            return controller.Problem(detail: error.Message, statusCode: statusCode);
        }
    }
}
