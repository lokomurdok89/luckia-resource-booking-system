using Bookings.Application.Abstractions.Correlation;

namespace Bookings.Api.Correlation;

internal sealed class HttpCorrelationContext(IHttpContextAccessor accessor) : ICorrelationContext
{
    internal const string Header = "X-Correlation-Id";

    public string CorrelationId => accessor.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N");
}
