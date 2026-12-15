using Bookings.Domain.ValueObjects;

namespace Bookings.Domain.Tests.Fixtures;

internal static class BookingSamples
{
    internal static readonly DateTimeOffset Now = new(2035, 1, 1, 0, 0, 0, TimeSpan.Zero);
    internal static readonly TimeProvider Clock = new FixedClock();
    internal static Booking Create(int start = 10, int end = 11, string resource = "Room-A") =>
        Booking.Create(new BookingId(Guid.NewGuid()), new ResourceId(resource), new Customer("Demo", new Email("demo@example.org")),
            Range(start, end), Clock);
    internal static DateRange Range(int start, int end) => new(Now.AddHours(start), Now.AddHours(end));
}
