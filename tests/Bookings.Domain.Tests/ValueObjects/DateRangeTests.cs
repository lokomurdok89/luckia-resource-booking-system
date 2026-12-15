using Bookings.Domain.Exceptions;
using Bookings.Domain.ValueObjects;
using Xunit;
using static Bookings.Domain.Tests.Fixtures.BookingSamples;

namespace Bookings.Domain.Tests.ValueObjects;

public sealed class DateRangeTests
{
    [Theory]
    [InlineData(11, 12, false)]
    [InlineData(9, 10, false)]
    [InlineData(10, 11, true)]
    [InlineData(9, 12, true)]
    [InlineData(9, 11, true)]
    public void Ranges_are_half_open(int start, int end, bool overlaps) =>
        Assert.Equal(overlaps, Range(10, 11).Overlaps(Range(start, end)));

    [Fact]
    public void Equivalent_offsets_are_equal_and_degenerate_ranges_fail()
    {
        var range = Range(10, 11);
        var other = new DateRange(range.Start.ToOffset(TimeSpan.FromHours(-3)), range.End.ToOffset(TimeSpan.FromHours(1)));
        Assert.Equal(range, other);
        Assert.True(range.Overlaps(other));
        Assert.Throws<InvalidBookingValueException>(() => new DateRange(range.Start, range.Start));
        Assert.Throws<InvalidBookingValueException>(() => new DateRange(range.End, range.Start));
        Assert.Throws<InvalidBookingValueException>(() => Create(0, 1));
    }
}
