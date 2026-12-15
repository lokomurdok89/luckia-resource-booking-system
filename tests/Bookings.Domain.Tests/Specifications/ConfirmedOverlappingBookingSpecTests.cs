using Bookings.Domain.Specifications;
using Xunit;
using static Bookings.Domain.Tests.Fixtures.BookingSamples;

namespace Bookings.Domain.Tests.Specifications;

public sealed class ConfirmedOverlappingBookingSpecTests
{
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
}
