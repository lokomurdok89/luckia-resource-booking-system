using System.Linq.Expressions;
using Bookings.Domain.Enums;
using Bookings.Domain.ValueObjects;

namespace Bookings.Domain.Specifications;

public sealed record ConfirmedOverlappingBookingSpec(ResourceId ResourceId, DateRange Range, BookingId ExcludeId)
{
    public Expression<Func<Booking, bool>> ToExpression()
    {
        var resourceId = ResourceId;
        var excludeId = ExcludeId;
        var start = Range.Start;
        var end = Range.End;

        return other => other.Status == BookingStatus.Confirmed && other.ResourceId == resourceId
            && other.Id != excludeId && other.Range.Start < end && other.Range.End > start;
    }
}
