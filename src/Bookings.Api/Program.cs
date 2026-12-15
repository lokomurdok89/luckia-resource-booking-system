using Bookings.Api.Extensions;
using Bookings.Api.Middleware;
using Bookings.Api.Realtime;
using Bookings.Messaging;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);
builder.Services
    .AddBookingLayers(builder.Configuration)
    .AddBookingHttpApi(builder.Configuration)
    .AddBookingHealthChecks()
    .AddBookingTelemetry(builder.Configuration, "bookings-api", tracing => tracing.AddAspNetCoreInstrumentation());

var app = builder.Build();
app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<ApiErrorMiddleware>();
app.UseStatusCodePages();
app.UseCors();
app.UseBookingHubOrigins();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapHub<BookingsHub>(BookingsHub.Path);
app.MapBookingHealth();

await app.InitializeBookingsDatabaseAsync();
await app.RunAsync();

public partial class Program;
