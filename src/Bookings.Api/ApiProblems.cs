using System.Text.Json;
using Bookings.Application;
using Bookings.Domain;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Bookings.Api;

internal static class ApiProblems
{
    internal static IActionResult FromModelState(ActionContext context)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var (rawKey, value) in context.ModelState)
        {
            if (value.Errors.Count == 0)
                continue;
            var key = rawKey.TrimStart('$', '.');
            if (key == "request" && context.ModelState.Keys.Any(x => x.StartsWith('$')))
                continue;
            if (key.Length > 0)
                key = string.Join('.', key.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
            errors[key.Length == 0 ? "body" : key] = [key is "start" or "end"
                ? OffsetDateJsonConverter.InvalidDate : "El valor no es válido."];
        }

        var result = new BadRequestObjectResult(Validation(context.HttpContext, errors));
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    internal static ProblemDetails FromException(HttpContext context, Exception exception) => exception switch
    {
        ValidationException invalid => Validation(context, invalid.Errors.GroupBy(x => x.PropertyName)
            .ToDictionary(x => x.Key, x => x.Select(y => y.ErrorMessage).Distinct().ToArray())),
        InvalidBookingValueException invalid => Validation(context,
            new Dictionary<string, string[]> { [invalid.Field] = [invalid.Message] }, invalid.Code),
        BookingNotFoundException missing => Create(context, StatusCodes.Status404NotFound, missing.Code, missing.Message),
        BookingOverlapException overlap => Create(context, StatusCodes.Status409Conflict, overlap.Code, overlap.Message),
        InvalidTransitionException transition => Create(context, StatusCodes.Status422UnprocessableEntity, transition.Code, transition.Message),
        _ => Create(context, StatusCodes.Status500InternalServerError, "server.error", "Error inesperado.")
    };

    private static ProblemDetails Validation(HttpContext context, Dictionary<string, string[]> errors, string code = "validation.failed")
    {
        var details = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Datos no válidos.",
            Instance = context.Request.Path
        };
        details.Extensions["code"] = code;
        return details;
    }

    private static ProblemDetails Create(HttpContext context, int status, string code, string title) =>
        new() { Status = status, Title = title, Instance = context.Request.Path, Extensions = { ["code"] = code } };
}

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
