namespace Bookings.Api.IntegrationTests.Persistence;

internal sealed class ConfirmationGate
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int arrivals;

    internal string? Resource { get; set; }
    internal int Arrivals => arrivals;

    internal async Task ArriveAsync(CancellationToken ct)
    {
        if (Interlocked.Increment(ref arrivals) == 2)
            ready.TrySetResult();
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
    }
}
