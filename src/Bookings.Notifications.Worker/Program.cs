using Bookings.Notifications.Worker;
using Npgsql;
using RabbitMQ.Client;

var builder = Host.CreateApplicationBuilder(args);
var database = builder.Configuration.GetConnectionString("Bookings")
    ?? throw new InvalidOperationException("ConnectionStrings:Bookings is required.");
var broker = new Uri(builder.Configuration.GetConnectionString("RabbitMq")
    ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq is required."));

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(database));
builder.Services.AddSingleton(new ConnectionFactory
{
    Uri = broker,
    AutomaticRecoveryEnabled = false,
    RequestedConnectionTimeout = TimeSpan.FromSeconds(3)
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<NotificationsConsumer>();
await builder.Build().RunAsync();
