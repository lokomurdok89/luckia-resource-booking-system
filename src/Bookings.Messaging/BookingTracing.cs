using System.Diagnostics;
using System.Text;
using Bookings.Contracts;

namespace Bookings.Messaging;

public static class BookingTracing
{
    public const string SourceName = "Bookings.Messaging";
    private const string TraceParent = "traceparent";
    private const string TraceState = "tracestate";
    private const int MaxTraceHeaderLength = 512;
    private static readonly ActivitySource Source = new(SourceName);

    internal static Activity? StartPublish(string? traceParent, string? traceState) =>
        Start("bookings.events publish", ActivityKind.Producer, BookingRoutes.Exchange, "publish",
            traceParent, traceState, isRemote: false);

    internal static Activity? StartProcess(IDictionary<string, object?>? headers) =>
        Start("bookings.notifications process", ActivityKind.Consumer, BookingRoutes.Queue, "process",
            ReadHeader(headers, TraceParent), ReadHeader(headers, TraceState), isRemote: true);

    internal static IDictionary<string, object?>? CreateHeaders(string? traceParent, string? traceState)
    {
        if (traceParent is null)
            return null;
        var headers = new Dictionary<string, object?> { [TraceParent] = traceParent };
        if (traceState is { Length: > 0 and <= MaxTraceHeaderLength })
            headers[TraceState] = traceState;
        return headers;
    }

    private static Activity? Start(string name, ActivityKind kind, string destination, string operation,
        string? traceParent, string? traceState, bool isRemote)
    {
        ActivityContext.TryParse(traceParent, traceState, isRemote, out var parent);
        var activity = Source.StartActivity(name, kind, parent);
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.destination.name", destination);
        activity?.SetTag("messaging.operation.name", operation);
        return activity;
    }

    private static string? ReadHeader(IDictionary<string, object?>? headers, string key) =>
        headers?.TryGetValue(key, out var value) is true ? value switch
        {
            byte[] bytes when bytes.Length <= MaxTraceHeaderLength => Encoding.ASCII.GetString(bytes),
            string text when text.Length <= MaxTraceHeaderLength => text,
            _ => null
        } : null;
}
