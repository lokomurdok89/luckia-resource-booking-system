using Bookings.Application.Abstractions.Messaging;
using Bookings.Application.Abstractions.Persistence;
using Bookings.Infrastructure.Messaging;
using Bookings.Infrastructure.Persistence.Repositories;
using Bookings.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace Bookings.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBookingsInfrastructure(this IServiceCollection services, string database, Uri broker)
    {
        services.AddDbContext<BookingsDbContext>(options => options.UseNpgsql(database));
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IBookingReadStore, BookingReadStore>();
        services.AddScoped<IUnitOfWork, BookingUnitOfWork>();
        services.AddScoped<IBookingEventOutbox, BookingEventOutbox>();
        services.AddSingleton(new ConnectionFactory
        {
            Uri = broker,
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(3)
        });
        return services.AddHostedService<OutboxPublisher>();
    }
}
