using Bookings.Domain.Exceptions;

namespace Bookings.Domain.ValueObjects;

public sealed record DateRange
{
    public DateTimeOffset Start { get; private set; }
    public DateTimeOffset End { get; private set; }

    private DateRange() { }

    public DateRange(DateTimeOffset start, DateTimeOffset end)
    {
        Start = Normalize(start);
        End = Normalize(end);
        if (Start >= End)
            throw new InvalidBookingValueException("end", "booking.invalid_range", "El fin debe ser posterior al inicio.");
    }

    public static DateTimeOffset Normalize(DateTimeOffset value)
    {
        // Match PostgreSQL timestamp resolution before checking boundaries.
        var ticks = value.UtcTicks;
        return new DateTimeOffset(ticks - ticks % 10, TimeSpan.Zero);
    }

    public bool Overlaps(DateRange other) => Start < other.End && End > other.Start;
}
