using System.Net.Mail;
using System.Text.Json;
using Bookings.Contracts;
using Bookings.Notifications.Worker.Models;

namespace Bookings.Notifications.Worker.Messaging;

internal static class BookingEventParser
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static Notification? Parse(string routingKey, ReadOnlyMemory<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var payload = document.RootElement;
            if (payload.ValueKind != JsonValueKind.Object || !HasOffset(payload, "occurredAtUtc")
                || !HasOffset(payload, "start") || !HasOffset(payload, "end"))
                return null;

            var parsed = routingKey switch
            {
                BookingRoutes.Confirmed when payload.Deserialize<BookingConfirmedV1>(Json) is { } message &&
                    HasBookingFields(message.ResourceId, message.OccurredAtUtc, message.Start, message.End, message.CustomerEmail) =>
                    new Notification(message.EventId, message.BookingId, routingKey, message.CorrelationId),
                BookingRoutes.Cancelled when payload.Deserialize<BookingCancelledV1>(Json) is { } message &&
                    HasBookingFields(message.ResourceId, message.OccurredAtUtc, message.Start, message.End, message.CustomerEmail) =>
                    new Notification(message.EventId, message.BookingId, routingKey, message.CorrelationId),
                _ => null
            };
            return parsed is { EventId: var id, BookingId: var booking, CorrelationId: { Length: > 0 and <= 100 } correlation }
                && id != Guid.Empty && booking != Guid.Empty
                && correlation.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':') ? parsed : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool HasOffset(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: >= 6 } date
        && (date.EndsWith('Z') || (date[^6] is '+' or '-') && date[^3] == ':');

    private static bool HasBookingFields(string? resource, DateTimeOffset occurredAt, DateTimeOffset start,
        DateTimeOffset end, string? email) =>
        !string.IsNullOrWhiteSpace(resource) && occurredAt != default && occurredAt.Offset == TimeSpan.Zero
        && start != default && start < end && MailAddress.TryCreate(email, out var address)
        && string.Equals(address.Address, email, StringComparison.Ordinal);
}
