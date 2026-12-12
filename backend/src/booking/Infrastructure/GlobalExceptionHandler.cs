using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace booking.Infrastructure
{
    // Turns any unhandled exception into a ProblemDetails response that carries no internal details.
    public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            // The client went away: nothing to answer and nothing worth an error entry.
            if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
            {
                logger.LogDebug("Request {Method} {Path} was cancelled by the client",
                    httpContext.Request.Method, httpContext.Request.Path.Value);
                return true;
            }

            // A malformed or oversized request is the client's mistake, not a server error.
            if (exception is BadHttpRequestException badRequest)
            {
                logger.LogInformation("Bad request for {Method} {Path}: {Status}",
                    httpContext.Request.Method, httpContext.Request.Path.Value, badRequest.StatusCode);
                await WriteAsync(httpContext, badRequest.StatusCode, "The request is not valid.", cancellationToken);
                return true;
            }

            logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path.Value);
            await WriteAsync(httpContext, StatusCodes.Status500InternalServerError, "An unexpected error occurred.", cancellationToken);
            return true;
        }

        private static Task WriteAsync(HttpContext httpContext, int status, string title, CancellationToken cancellationToken)
        {
            httpContext.Response.StatusCode = status;
            return httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = title,
                Extensions = { ["traceId"] = httpContext.TraceIdentifier }
            }, options: null, contentType: "application/problem+json", cancellationToken);
        }
    }
}
