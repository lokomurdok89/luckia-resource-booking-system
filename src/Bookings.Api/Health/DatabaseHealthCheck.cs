using Bookings.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Bookings.Api.Health;

internal sealed class DatabaseHealthCheck(BookingsDbContext database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct) =>
        await database.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
}
