namespace Bookings.Application.Models.Messaging;

public sealed record BookingIntegrationData(Guid EventId, DateTimeOffset OccurredAtUtc,
    string CorrelationId, Guid BookingId, string ResourceId, DateTimeOffset Start,
    DateTimeOffset End, string CustomerEmail);
