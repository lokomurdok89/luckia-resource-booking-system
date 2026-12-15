namespace Bookings.Api.IntegrationTests.Fixtures;

internal sealed class ApiTestClock : TimeProvider
{
    private long frozenUtcTicks;

    public override DateTimeOffset GetUtcNow()
    {
        var ticks = Interlocked.Read(ref frozenUtcTicks);
        return ticks == 0 ? base.GetUtcNow() : new DateTimeOffset(ticks, TimeSpan.Zero);
    }

    internal void Freeze() => Interlocked.Exchange(ref frozenUtcTicks, base.GetUtcNow().UtcTicks);

    internal void Advance(TimeSpan elapsed) => Interlocked.Add(ref frozenUtcTicks, elapsed.Ticks);

    internal void Resume() => Interlocked.Exchange(ref frozenUtcTicks, 0);
}
