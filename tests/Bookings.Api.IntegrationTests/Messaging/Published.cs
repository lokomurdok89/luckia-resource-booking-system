namespace Bookings.Api.IntegrationTests.Messaging;

internal sealed record Published<T>(T Message, string? MessageId, string? CorrelationId,
    string? TraceParent, string? TraceState);
