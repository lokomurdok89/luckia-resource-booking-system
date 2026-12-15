using Bookings.Api.Health;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Bookings.Api.Extensions;

internal static class BookingHealthExtensions
{
    internal static IServiceCollection AddBookingHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("postgresql", timeout: TimeSpan.FromSeconds(4))
            .AddCheck<RabbitHealthCheck>("rabbitmq", timeout: TimeSpan.FromSeconds(4));
        return services;
    }

    internal static void MapBookingHealth(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
            {
                status = report.Status.ToString(),
                checks = report.Entries.ToDictionary(x => x.Key, x => x.Value.Status.ToString())
            }, cancellationToken: context.RequestAborted)
        });
}
