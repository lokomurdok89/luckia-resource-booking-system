using Bookings.Application.Models.Messaging;

namespace Bookings.Infrastructure;

public sealed class OutboxMessage
{
    private OutboxMessage() { }

    internal OutboxMessage(BookingIntegrationData data, string routingKey, string payload, string? traceParent, string? traceState)
    {
        EventId = data.EventId;
        BookingId = data.BookingId;
        RoutingKey = routingKey;
        Payload = payload;
        OccurredAtUtc = data.OccurredAtUtc;
        CorrelationId = data.CorrelationId;
        TraceParent = traceParent;
        TraceState = traceState;
    }

    public Guid EventId { get; private set; }
    public Guid BookingId { get; private set; }
    public string RoutingKey { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public string CorrelationId { get; private set; } = null!;
    public string? TraceParent { get; private set; }
    public string? TraceState { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    internal void MarkProcessed(DateTimeOffset now) => ProcessedAtUtc = now;
}
