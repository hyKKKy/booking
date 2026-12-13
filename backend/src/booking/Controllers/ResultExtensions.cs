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
                ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status500InternalServerError
            };

            var problem = controller.Problem(detail: error.Message, statusCode: statusCode);
            foreach (var (key, value) in error.Details ?? new Dictionary<string, object?>())
            {
                ((ProblemDetails)problem.Value!).Extensions[key] = value;
            }

            return problem;
        }
    }
}
