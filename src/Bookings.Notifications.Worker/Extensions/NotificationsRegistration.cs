using Bookings.Notifications.Worker.Messaging;
using Bookings.Notifications.Worker.Persistence;
using Npgsql;
using RabbitMQ.Client;

namespace Bookings.Notifications.Worker.Extensions;

internal static class NotificationsRegistration
{
    internal static IServiceCollection AddBookingNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        var database = configuration.GetConnectionString("Bookings")
            ?? throw new InvalidOperationException("ConnectionStrings:Bookings is required.");
        var broker = new Uri(configuration.GetConnectionString("RabbitMq")
            ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq is required."));

        services.AddSingleton(_ => NpgsqlDataSource.Create(database));
        services.AddSingleton(new ConnectionFactory
        {
            Uri = broker,
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(3)
        });
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<NotificationStore>();
        return services.AddHostedService<NotificationsConsumer>();
    }
}
