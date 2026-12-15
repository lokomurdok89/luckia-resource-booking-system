using Bookings.Api.IntegrationTests.Messaging;
using Bookings.Api.IntegrationTests.Persistence;
using Bookings.Application.Abstractions.Persistence;
using Bookings.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RabbitMQ.Client;

namespace Bookings.Api.IntegrationTests.Fixtures;

public sealed class ApiFixture : WebApplicationFactory<Program>
{
    private readonly ConfirmationGate gate = new();
    internal ApiTestClock Clock { get; } = new();
    private static string Broker => Environment.GetEnvironmentVariable("ConnectionStrings__RabbitMq")
        ?? throw new InvalidOperationException("Run node scripts/test.mjs to start the isolated PostgreSQL/RabbitMQ test stack.");

    internal ConfirmationGate Gate => gate;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Seed:Enabled", "false");
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            var implementation = services.Last(x => x.ServiceType == typeof(IBookingRepository)).ImplementationType!;
            services.RemoveAll<IBookingRepository>();
            services.AddScoped<IBookingRepository>(sp =>
                new GatedRepository((IBookingRepository)ActivatorUtilities.CreateInstance(sp, implementation), gate));
        });
    }

    internal async Task<string[]> OutboxKeysAsync(Guid bookingId)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BookingsDbContext>().Outbox
            .Where(x => x.BookingId == bookingId).OrderBy(x => x.OccurredAtUtc).Select(x => x.RoutingKey).ToArrayAsync();
    }

    internal async Task<BrokerObserver> ObserveAsync()
    {
        var connection = await new ConnectionFactory
        {
            Uri = new Uri(Broker),
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        }.CreateConnectionAsync();
        try
        {
            var channel = await connection.CreateChannelAsync();
            await channel.ExchangeDeclareAsync(Bookings.Contracts.BookingRoutes.Exchange, ExchangeType.Topic, durable: true);
            var queue = await channel.QueueDeclareAsync("", durable: false, exclusive: true, autoDelete: true);
            await channel.QueueBindAsync(queue.QueueName, Bookings.Contracts.BookingRoutes.Exchange, "booking.*.v1");
            return new BrokerObserver(connection, channel, queue.QueueName);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
