namespace Bookings.Notifications.Worker.Models;

internal sealed record Notification(Guid EventId, Guid BookingId, string Kind, string CorrelationId);
