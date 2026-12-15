using Bookings.Domain.ValueObjects;

namespace Bookings.Domain.Events;

public sealed record BookingCancelled(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc,
    ResourceId ResourceId, DateRange Range, Email CustomerEmail, string? Reason)
    : BookingEvent(EventId, BookingId, OccurredAtUtc);
