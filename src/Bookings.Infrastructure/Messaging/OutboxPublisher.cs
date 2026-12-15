using System.Diagnostics;
using System.Text;
using Bookings.Contracts;
using Bookings.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Bookings.Infrastructure.Messaging;

internal sealed class OutboxPublisher(IServiceScopeFactory scopes, ConnectionFactory rabbit, TimeProvider clock,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private static readonly TimeSpan RejectionCooldown = TimeSpan.FromSeconds(30);
    private readonly Dictionary<Guid, DateTimeOffset> deferredBookings = [];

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
        var now = clock.GetUtcNow();
        foreach (var expired in deferredBookings.Where(x => x.Value <= now).Select(x => x.Key).ToArray())
            deferredBookings.Remove(expired);

        var query = db.Outbox.Where(x => x.ProcessedAtUtc == null);
        if (deferredBookings.Count > 0)
        {
            var deferredIds = deferredBookings.Keys.ToArray();
            query = query.Where(x => !deferredIds.Contains(x.BookingId));
        }
        var pending = await query.OrderBy(x => x.OccurredAtUtc).ThenBy(x => x.EventId).Take(20).ToListAsync(ct);

        if (pending.Count == 0)
            return;

        await using var connection = await rabbit.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await BookingTopology.DeclareAsync(channel, ct);

        foreach (var message in pending)
        {
            ct.ThrowIfCancellationRequested();
            if (deferredBookings.ContainsKey(message.BookingId))
                continue;

            try
            {
                await PublishAsync(channel, message, ct);
            }
            catch (Exception error) when (!ct.IsCancellationRequested && IsPublicationRejection(error))
            {
                // Keep later events for the same booking behind the rejected event.
                var retryAt = clock.GetUtcNow() + RejectionCooldown;
                deferredBookings[message.BookingId] = retryAt;
                logger.LogWarning("Outbox event {EventId} rejected ({ErrorType}); booking {BookingId} deferred until {RetryAtUtc}.",
                    message.EventId, error.GetType().Name, message.BookingId, retryAt);
                if (!channel.IsOpen)
                    return;
                continue;
            }
            message.MarkProcessed(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Published {EventId} with correlation {CorrelationId}", message.EventId, message.CorrelationId);
        }
    }

    private static bool IsPublicationRejection(Exception error) => error is
        PublishException { IsReturn: true } or WireFormattingException
        // AMQP basic.publish (60, 40) precondition failure is attributed to this send, not setup or transport.
        or OperationInterruptedException { ShutdownReason: { ReplyCode: 406, ClassId: 60, MethodId: 40 } };

    private static async Task PublishAsync(IChannel channel, OutboxMessage message, CancellationToken ct)
    {
        using var span = BookingTracing.StartPublish(message.TraceParent, message.TraceState);
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = message.EventId.ToString(),
            CorrelationId = message.CorrelationId,
            Headers = BookingTracing.CreateHeaders(span?.Id ?? message.TraceParent, span?.TraceStateString ?? message.TraceState)
        };
        try
        {
            await channel.BasicPublishAsync(BookingRoutes.Exchange, message.RoutingKey, mandatory: true,
                properties, Encoding.UTF8.GetBytes(message.Payload), ct);
        }
        catch (Exception error)
        {
            span?.SetStatus(ActivityStatusCode.Error, error.GetType().Name);
            throw;
        }
    }
}
