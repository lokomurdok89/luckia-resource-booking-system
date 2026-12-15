using Bookings.Api.Errors;
using Microsoft.AspNetCore.Mvc;

namespace Bookings.Api.Middleware;

internal sealed class ApiErrorMiddleware(RequestDelegate next, ILogger<ApiErrorMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected; there is no response to write.
        }
        catch (Exception error) when (!context.Response.HasStarted)
        {
            var problem = ApiProblems.FromException(context, error);
            if (problem.Status == 500)
                logger.LogError("Unhandled API failure {ErrorType}", error.GetType().Name);

            context.Response.StatusCode = problem.Status!.Value;
            if (problem is ValidationProblemDetails validation)
                await context.Response.WriteAsJsonAsync(validation, options: null, contentType: "application/problem+json",
                    cancellationToken: context.RequestAborted);
            else
                await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json",
                    cancellationToken: context.RequestAborted);
        }
    }
}
