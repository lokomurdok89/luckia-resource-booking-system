namespace Bookings.Contracts;

public sealed record BookingConfirmedV1(Guid EventId, DateTimeOffset OccurredAtUtc, string CorrelationId,
    Guid BookingId, string ResourceId, DateTimeOffset Start, DateTimeOffset End, string CustomerEmail);

public sealed record BookingCancelledV1(Guid EventId, DateTimeOffset OccurredAtUtc, string CorrelationId,
    Guid BookingId, string ResourceId, DateTimeOffset Start, DateTimeOffset End, string CustomerEmail, string? Reason);

public static class BookingRoutes
{
    public const string Exchange = "bookings.events";
    public const string Confirmed = "booking.confirmed.v1";
    public const string Cancelled = "booking.cancelled.v1";
    public const string Queue = "bookings.notifications";
    public const string DeadLetterExchange = "bookings.dead";
    public const string DeadLetterQueue = "bookings.notifications.dlq";
    public const string DeadLetterKey = "notification.failed";
}
