namespace Bookings.Domain.Tests.Fixtures;

internal sealed class FixedClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => BookingSamples.Now;
}
