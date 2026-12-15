using Bookings.Api.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Bookings.Api.IntegrationTests.Realtime;

internal sealed class FailingBookingHubLifetimeManager(ILogger<DefaultHubLifetimeManager<BookingsHub>> logger)
    : DefaultHubLifetimeManager<BookingsHub>(logger)
{
    internal int Attempts { get; private set; }

    public override Task SendAllAsync(string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        Attempts++;
        return Task.FromException(new InvalidOperationException("Test SignalR transport unavailable."));
    }
}
