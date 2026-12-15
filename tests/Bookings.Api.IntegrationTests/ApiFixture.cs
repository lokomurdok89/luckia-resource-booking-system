using Bookings.Application;
using Bookings.Domain;
using Bookings.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RabbitMQ.Client;

namespace Bookings.Api.IntegrationTests;

public sealed class ApiFixture : WebApplicationFactory<Program>
{
    private readonly ConfirmationGate gate = new();
    private static string Broker => Environment.GetEnvironmentVariable("ConnectionStrings__RabbitMq")
        ?? throw new InvalidOperationException("Run node scripts/test.mjs to start the isolated PostgreSQL/RabbitMQ test stack.");

    internal ConfirmationGate Gate => gate;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Seed:Enabled", "false");
        builder.ConfigureServices(services =>
        {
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

    private sealed class GatedRepository(IBookingRepository inner, ConfirmationGate gate) : IBookingRepository
    {
        public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct) => inner.GetByIdAsync(id, ct);

        public Task AddAsync(Booking booking, CancellationToken ct) => inner.AddAsync(booking, ct);

        public async Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct)
        {
            var overlaps = await inner.AnyAsync(spec, ct);
            if (!overlaps && gate.Resource == spec.ResourceId.Value)
                await gate.ArriveAsync(ct);
            return overlaps;
        }
    }
}

internal sealed class ConfirmationGate
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int arrivals;

    internal string? Resource { get; set; }
    internal int Arrivals => arrivals;

    internal async Task ArriveAsync(CancellationToken ct)
    {
        if (Interlocked.Increment(ref arrivals) == 2)
            ready.TrySetResult();
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
    }
}
