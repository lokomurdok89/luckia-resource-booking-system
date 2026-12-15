using Bookings.Notifications.Worker.Extensions;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddBookingNotifications(builder.Configuration);
await builder.Build().RunAsync();
