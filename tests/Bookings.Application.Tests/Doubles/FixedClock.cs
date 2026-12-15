namespace Bookings.Application.Tests.Doubles;

internal sealed class FixedClock : TimeProvider
{
    internal static readonly DateTimeOffset Now = new(2035, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}
