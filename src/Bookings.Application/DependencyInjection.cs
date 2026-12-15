using Bookings.Application.Behaviors;
using Bookings.Application.Features.Bookings.CreateBooking;
using Bookings.Application.Features.Bookings.Events;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bookings.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBookingsApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<BookingDomainEventHandler>();
        services.AddValidatorsFromAssemblyContaining<CreateBookingValidator>(includeInternalTypes: true);
        return services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssemblyContaining<CreateBookingCommand>();
            config.AddOpenBehavior(typeof(LoggingBehavior<,>));
            config.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
    }
}
