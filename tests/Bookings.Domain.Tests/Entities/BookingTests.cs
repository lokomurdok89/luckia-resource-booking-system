using Bookings.Domain.Enums;
using Bookings.Domain.Events;
using Bookings.Domain.Exceptions;
using Xunit;
using static Bookings.Domain.Tests.Fixtures.BookingSamples;

namespace Bookings.Domain.Tests.Entities;

public sealed class BookingTests
{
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
}
