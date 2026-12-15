using Bookings.Api.Realtime;

namespace Bookings.Api.Extensions;

internal static class BookingHubExtensions
{
    internal static void UseBookingHubOrigins(this WebApplication app)
    {
        var origin = BookingApiExtensions.GetUiOrigin(app.Configuration);
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var ui) || ui.Scheme is not ("http" or "https")
            || ui.AbsolutePath != "/" || ui.UserInfo.Length != 0 || ui.Query.Length != 0 || ui.Fragment.Length != 0)
            throw new InvalidOperationException("Cors:Origin must be a single HTTP(S) UI origin.");

        var allowedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ui.GetLeftPart(UriPartial.Authority) };
        if (ui.Host is "localhost" or "127.0.0.1")
        {
            var loopbackHost = ui.Host == "localhost" ? "127.0.0.1" : "localhost";
            allowedOrigins.Add(new UriBuilder(ui) { Host = loopbackHost }.Uri.GetLeftPart(UriPartial.Authority));
        }

        // Browsers do not apply the HTTP CORS policy to WebSocket upgrades.
        app.UseWhen(context => context.Request.Path.StartsWithSegments(BookingsHub.Path), hub =>
        {
            hub.UseWebSockets();
            hub.Use((context, next) =>
            {
                var origins = context.Request.Headers.Origin;
                if (context.WebSockets.IsWebSocketRequest && origins.Count > 0 &&
                    (origins.Count != 1 || !allowedOrigins.Contains(origins.ToString())))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }
                return next(context);
            });
        });
    }
}
