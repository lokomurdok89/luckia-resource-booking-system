using Bookings.Domain.ValueObjects;

namespace Bookings.Domain.Events;

public sealed record BookingCreated(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc)
    : BookingEvent(EventId, BookingId, OccurredAtUtc);
