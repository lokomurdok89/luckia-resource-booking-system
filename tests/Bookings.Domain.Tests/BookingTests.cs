using Bookings.Domain;
using Xunit;

namespace Bookings.Domain.Tests;

public sealed class BookingTests
{
    private static readonly DateTimeOffset Now = new(2035, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeProvider Clock = new FixedClock();
    private static Booking Create(int start = 10, int end = 11, string resource = "Room-A") =>
        Booking.Create(new BookingId(Guid.NewGuid()), new ResourceId(resource), new Customer("Demo", new Email("demo@example.org")),
            Range(start, end), Clock);
    private static DateRange Range(int start, int end) => new(Now.AddHours(start), Now.AddHours(end));

    [Fact]
    public void Creation_sets_pending_and_records_creation()
    {
        var booking = Create();
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal(Now, booking.CreatedAt);
        Assert.IsType<BookingCreated>(Assert.Single(booking.DomainEvents));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Can_cancel_pending_or_confirmed_and_cancelled_is_terminal(bool confirmed)
    {
        var booking = Create();
        if (confirmed)
        {
            booking.Confirm(false, Clock);
            Assert.Equal(Now, booking.ConfirmedAt);
            Assert.IsType<BookingConfirmed>(booking.DomainEvents[^1]);
            Assert.Throws<InvalidTransitionException>(() => booking.Confirm(false, Clock));
        }

        booking.Cancel("  Change  ", Clock);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(Now, booking.CancelledAt);
        Assert.Equal("Change", Assert.IsType<BookingCancelled>(booking.DomainEvents[^1]).Reason);
        Assert.Throws<InvalidTransitionException>(() => booking.Cancel(null, Clock));
        Assert.Throws<InvalidTransitionException>(() => booking.Confirm(true, Clock));
        Assert.Equal(confirmed ? 3 : 2, booking.DomainEvents.Count);
    }

    [Fact]
    public void Overlap_does_not_change_booking_or_record_event()
    {
        var booking = Create();
        Assert.Throws<BookingOverlapException>(() => booking.Confirm(true, Clock));
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Null(booking.ConfirmedAt);
        Assert.Single(booking.DomainEvents);
    }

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

    [Fact]
    public void Spec_counts_only_confirmed_reservations_for_same_resource_other_than_self()
    {
        var target = Create();
        var spec = new ConfirmedOverlappingBookingSpec(target.ResourceId, target.Range, target.Id).ToExpression().Compile();
        var pending = Create();
        var cancelled = Create();
        cancelled.Confirm(false, Clock);
        cancelled.Cancel(null, Clock);
        var differentResource = Create(resource: "Room-B");
        differentResource.Confirm(false, Clock);
        var adjacent = Create(11, 12);
        adjacent.Confirm(false, Clock);
        target.Confirm(false, Clock);
        var overlapping = Create(9, 11);
        overlapping.Confirm(false, Clock);

        Assert.Equal(new[] { overlapping }, new[] { target, pending, cancelled, differentResource, adjacent, overlapping }.Where(spec));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
