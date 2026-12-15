using System.Diagnostics;
using System.Text.Json;
using Bookings.Application.Abstractions.Messaging;
using Bookings.Application.Models.Messaging;
using Bookings.Contracts;

namespace Bookings.Infrastructure.Messaging;

internal sealed class BookingEventOutbox(BookingsDbContext db) : IBookingEventOutbox
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void AddConfirmed(BookingIntegrationData data) =>
        Add(data, BookingRoutes.Confirmed, new BookingConfirmedV1(data.EventId, data.OccurredAtUtc, data.CorrelationId,
            data.BookingId, data.ResourceId, data.Start, data.End, data.CustomerEmail));

    public void AddCancelled(BookingIntegrationData data, string? reason) =>
        Add(data, BookingRoutes.Cancelled, new BookingCancelledV1(data.EventId, data.OccurredAtUtc, data.CorrelationId,
            data.BookingId, data.ResourceId, data.Start, data.End, data.CustomerEmail, reason));

    private void Add<T>(BookingIntegrationData data, string routingKey, T message)
    {
        var activity = Activity.Current is { IdFormat: ActivityIdFormat.W3C } w3c ? w3c : null;
        db.Outbox.Add(new OutboxMessage(data, routingKey, JsonSerializer.Serialize(message, Json),
            activity?.Id, activity?.TraceStateString));
    }
}
