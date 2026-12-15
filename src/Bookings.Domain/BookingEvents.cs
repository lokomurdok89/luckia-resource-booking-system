namespace Bookings.Domain;

public abstract record BookingEvent(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc);

public sealed record BookingCreated(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc)
    : BookingEvent(EventId, BookingId, OccurredAtUtc);

public sealed record BookingConfirmed(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc,
    ResourceId ResourceId, DateRange Range, Email CustomerEmail)
    : BookingEvent(EventId, BookingId, OccurredAtUtc);

public sealed record BookingCancelled(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc,
    ResourceId ResourceId, DateRange Range, Email CustomerEmail, string? Reason)
    : BookingEvent(EventId, BookingId, OccurredAtUtc);
