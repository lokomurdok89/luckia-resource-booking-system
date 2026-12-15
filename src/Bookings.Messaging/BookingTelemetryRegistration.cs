using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Bookings.Messaging;

internal static class BookingTelemetryRegistration
{
    internal static IServiceCollection AddBookingTelemetry(this IServiceCollection services, IConfiguration configuration,
        string defaultServiceName, Action<TracerProviderBuilder>? configure = null)
    {
        var endpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var serviceName = configuration["OTEL_SERVICE_NAME"];
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(string.IsNullOrWhiteSpace(serviceName) ? defaultServiceName : serviceName))
            .WithTracing(tracing =>
            {
                tracing.AddSource(BookingTracing.SourceName);
                configure?.Invoke(tracing);
                if (!string.IsNullOrWhiteSpace(endpoint))
                    tracing.AddOtlpExporter(options =>
                    {
                        options.Endpoint = new Uri(endpoint, UriKind.Absolute);
                        options.Protocol = OtlpExportProtocol.Grpc;
                    });
            });
        return services;
    }
}
