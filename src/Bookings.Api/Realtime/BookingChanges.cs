using Microsoft.AspNetCore.SignalR;

namespace Bookings.Api.Realtime;

public sealed class BookingChanges(IHubContext<BookingsHub> hub, ILogger<BookingChanges> logger)
{
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(1);

    public async Task PublishAsync(Guid id)
    {
        using var timeout = new CancellationTokenSource(PublishTimeout);
        try
        {
            await hub.Clients.All.SendAsync("BookingChanged", id.ToString("D"), timeout.Token);
        }
        catch (Exception error)
        {
            // The booking is already committed; a failed live hint must not change the HTTP result.
            logger.LogWarning("Live booking update could not be sent ({ErrorType})", error.GetType().Name);
        }
    }
}
