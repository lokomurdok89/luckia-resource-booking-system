using Bookings.Domain.ValueObjects;

namespace Bookings.Domain.Events;

public sealed record BookingConfirmed(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc,
    ResourceId ResourceId, DateRange Range, Email CustomerEmail)
    : BookingEvent(EventId, BookingId, OccurredAtUtc);
