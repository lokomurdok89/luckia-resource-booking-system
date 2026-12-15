using System.Text;
using Bookings.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Bookings.Infrastructure;

internal sealed class OutboxPublisher(IServiceScopeFactory scopes, ConnectionFactory rabbit, TimeProvider clock,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await PublishPendingAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Outbox batch not completed ({ErrorType}); pending messages will retry.", e.GetType().Name);
            }
        }
    }

    private async Task PublishPendingAsync(CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var ct = timeout.Token;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        var pending = await db.Outbox.Where(x => x.ProcessedAtUtc == null)
            .OrderBy(x => x.OccurredAtUtc).ThenBy(x => x.EventId).Take(20).ToListAsync(ct);

        if (pending.Count == 0)
            return;

        await using var connection = await rabbit.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await DeclareTopologyAsync(channel, ct);

        foreach (var message in pending)
        {
            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                MessageId = message.EventId.ToString(),
                CorrelationId = message.CorrelationId
            };
            await channel.BasicPublishAsync(BookingRoutes.Exchange, message.RoutingKey, mandatory: true,
                properties, Encoding.UTF8.GetBytes(message.Payload), ct);

            message.MarkProcessed(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Published {EventId} with correlation {CorrelationId}", message.EventId, message.CorrelationId);
        }
    }

    private static async Task DeclareTopologyAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(BookingRoutes.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.ExchangeDeclareAsync(BookingRoutes.DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(BookingRoutes.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(BookingRoutes.DeadLetterQueue, BookingRoutes.DeadLetterExchange,
            BookingRoutes.DeadLetterKey, cancellationToken: ct);
        await channel.QueueDeclareAsync(BookingRoutes.Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = BookingRoutes.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = BookingRoutes.DeadLetterKey
            }, cancellationToken: ct);
        await channel.QueueBindAsync(BookingRoutes.Queue, BookingRoutes.Exchange, BookingRoutes.Confirmed, cancellationToken: ct);
        await channel.QueueBindAsync(BookingRoutes.Queue, BookingRoutes.Exchange, BookingRoutes.Cancelled, cancellationToken: ct);
    }
}
