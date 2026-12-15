using Bookings.Application.Features.Bookings.ConfirmBooking;
using Bookings.Application.Tests.Doubles;
using Bookings.Domain.Enums;
using Bookings.Domain.Exceptions;
using Bookings.Domain.Specifications;
using Xunit;

namespace Bookings.Application.Tests.Features;

public sealed class ConfirmBookingHandlerTests
{
    private static readonly TimeProvider Clock = new FixedClock();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirm_checks_spec_and_commits_only_on_success(bool overlap)
    {
        var repo = new BookingStoreDouble(overlap);
        var handler = new ConfirmBookingHandler(repo, repo, Clock);
        var command = new ConfirmBookingCommand(repo.Booking.Id.Value);
        if (overlap)
        {
            await Assert.ThrowsAsync<BookingOverlapException>(() => handler.Handle(command, default));
            Assert.Equal(0, repo.Commits);
            Assert.Equal(BookingStatus.Pending, repo.Booking.Status);
            Assert.Single(repo.Booking.DomainEvents);
        }
        else
        {
            var result = await handler.Handle(command, default);
            Assert.Equal("Confirmed", result.Status);
            Assert.Equal(1, repo.Commits);
        }

        Assert.Equal(new ConfirmedOverlappingBookingSpec(repo.Booking.ResourceId, repo.Booking.Range, repo.Booking.Id),
            repo.LastSpec);
    }

    [Fact]
    public async Task Confirm_does_not_query_overlap_if_transition_is_invalid()
    {
        var repo = new BookingStoreDouble(true);
        repo.Booking.Cancel(null, Clock);
        var handler = new ConfirmBookingHandler(repo, repo, Clock);
        await Assert.ThrowsAsync<InvalidTransitionException>(() =>
            handler.Handle(new ConfirmBookingCommand(repo.Booking.Id.Value), default));
        Assert.Null(repo.LastSpec);
        Assert.Equal(0, repo.Commits);
    }
}
