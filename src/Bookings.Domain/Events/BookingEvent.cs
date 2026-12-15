using Bookings.Domain.ValueObjects;

namespace Bookings.Domain.Events;

public abstract record BookingEvent(Guid EventId, BookingId BookingId, DateTimeOffset OccurredAtUtc);
