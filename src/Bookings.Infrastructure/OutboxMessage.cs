using System.Text.Json;
using Bookings.Application;
using Bookings.Contracts;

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

internal sealed class BookingEventOutbox(BookingsDbContext db) : IBookingEventOutbox
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void AddConfirmed(BookingIntegrationData data) =>
        Add(data, BookingRoutes.Confirmed, new BookingConfirmedV1(data.EventId, data.OccurredAtUtc, data.CorrelationId,
            data.BookingId, data.ResourceId, data.Start, data.End, data.CustomerEmail));

    public void AddCancelled(BookingIntegrationData data, string? reason) =>
        Add(data, BookingRoutes.Cancelled, new BookingCancelledV1(data.EventId, data.OccurredAtUtc, data.CorrelationId,
            data.BookingId, data.ResourceId, data.Start, data.End, data.CustomerEmail, reason));

    private void Add<T>(BookingIntegrationData data, string routingKey, T message) =>
        db.Outbox.Add(new OutboxMessage(data, routingKey, JsonSerializer.Serialize(message, Json)));
}
