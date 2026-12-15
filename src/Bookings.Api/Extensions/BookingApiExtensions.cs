using Bookings.Api.Correlation;
using Bookings.Api.Errors;
using Bookings.Api.Realtime;
using Bookings.Api.Serialization;
using Bookings.Application;
using Bookings.Application.Abstractions.Correlation;
using Bookings.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Bookings.Api.Extensions;

internal static class BookingApiExtensions
{
    internal static IServiceCollection AddBookingLayers(this IServiceCollection services, IConfiguration configuration)
    {
        var database = configuration.GetConnectionString("Bookings")
            ?? throw new InvalidOperationException("ConnectionStrings:Bookings is required.");
        var broker = new Uri(configuration.GetConnectionString("RabbitMq")
            ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq is required."));

        return services.AddBookingsApplication().AddBookingsInfrastructure(database, broker);
    }

    internal static IServiceCollection AddBookingHttpApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddSignalR();
        services.AddSingleton<BookingChanges>();
        services.AddScoped<ICorrelationContext, HttpCorrelationContext>();
        services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new OffsetDateJsonConverter()));
        services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = ApiProblems.FromModelState);
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions.TryAdd("code", "http.request_failed");
            context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
        });
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(GetUiOrigin(configuration)).AllowAnyHeader().AllowAnyMethod()
            .WithExposedHeaders("Location", HttpCorrelationContext.Header)));
        return services;
    }

    internal static string GetUiOrigin(IConfiguration configuration) =>
        configuration["Cors:Origin"] ?? "http://localhost:4200";
}
