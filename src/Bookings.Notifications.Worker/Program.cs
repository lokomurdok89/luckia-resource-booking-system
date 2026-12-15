using Bookings.Messaging;
using Bookings.Notifications.Worker.Extensions;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddBookingTelemetry(builder.Configuration, "bookings-worker")
    .AddBookingNotifications(builder.Configuration);
await builder.Build().RunAsync();
