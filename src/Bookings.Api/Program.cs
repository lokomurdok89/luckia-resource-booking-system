using Bookings.Api.Extensions;
using Bookings.Api.Middleware;

var builder = WebApplication.CreateBuilder(args);
builder.Services
    .AddBookingLayers(builder.Configuration)
    .AddBookingHttpApi(builder.Configuration)
    .AddBookingHealthChecks();

var app = builder.Build();
app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<ApiErrorMiddleware>();
app.UseStatusCodePages();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapBookingHealth();

await app.InitializeBookingsDatabaseAsync();
await app.RunAsync();

public partial class Program;
