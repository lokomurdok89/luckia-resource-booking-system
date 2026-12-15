using Bookings.Application.Models.Messaging;

namespace Bookings.Infrastructure;

public sealed class OutboxMessage
{
    private OutboxMessage() { }

    internal OutboxMessage(BookingIntegrationData data, string routingKey, string payload)
    {
        EventId = data.EventId;
        BookingId = data.BookingId;
        RoutingKey = routingKey;
        Payload = payload;
        OccurredAtUtc = data.OccurredAtUtc;
        CorrelationId = data.CorrelationId;
    }

    public Guid EventId { get; private set; }
    public Guid BookingId { get; private set; }
    public string RoutingKey { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public string CorrelationId { get; private set; } = null!;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    internal void MarkProcessed(DateTimeOffset now) => ProcessedAtUtc = now;
}
