using System.Diagnostics;
using System.Net.Sockets;
using Bookings.Contracts;
using Bookings.Messaging;
using Bookings.Notifications.Worker.Persistence;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Bookings.Notifications.Worker.Messaging;

internal sealed class NotificationsConsumer(ConnectionFactory rabbit, NotificationStore store,
    IConfiguration configuration, ILogger<NotificationsConsumer> logger) : BackgroundService
{
    private readonly int maxAttempts = Math.Clamp(configuration.GetValue("Notifications:MaxAttempts", 3), 1, 10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await store.InitializeAsync(stoppingToken);
                await ConsumeAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Notification consumer disconnected ({ErrorType}); reconnecting.", e.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task ConsumeAsync(CancellationToken ct)
    {
        await using var connection = await rabbit.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await BookingTopology.DeclareAsync(channel, ct);
        await channel.BasicQosAsync(0, 1, global: false, cancellationToken: ct);
        var receiver = new AsyncEventingBasicConsumer(channel);
        receiver.ReceivedAsync += async (_, delivery) =>
        {
            using var span = BookingTracing.StartProcess(delivery.BasicProperties.Headers);
            try
            {
                await ProcessAsync(channel, delivery, span, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                span?.SetStatus(ActivityStatusCode.Error, e.GetType().Name);
                // Disposing the channel returns any message whose acknowledgement did not reach the broker.
                logger.LogWarning("Delivery interrupted ({ErrorType}); recycling the channel.", e.GetType().Name);
                closed.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(BookingRoutes.Queue, autoAck: false, receiver, ct);
        await closed.Task.WaitAsync(ct);
    }

    private async Task ProcessAsync(IChannel channel, BasicDeliverEventArgs delivery, Activity? span, CancellationToken ct)
    {
        var notification = BookingEventParser.Parse(delivery.RoutingKey, delivery.Body);
        if (notification is null)
        {
            span?.SetStatus(ActivityStatusCode.Error, "invalid_event");
            logger.LogWarning("Rejected malformed booking event");
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, ct);
            return;
        }

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            bool inserted;
            try
            {
                inserted = await store.InsertAsync(notification, ct);
            }
            catch (Exception e) when (e is (NpgsqlException or SocketException or TimeoutException) && !ct.IsCancellationRequested)
            {
                logger.LogWarning("Notification {EventId} attempt {Attempt}/{MaxAttempts} failed ({ErrorType})",
                    notification.EventId, attempt, maxAttempts, e.GetType().Name);
                if (attempt < maxAttempts)
                    await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), ct);
                continue;
            }

            if (inserted)
                logger.LogInformation("Notification recorded for {EventId}, booking {BookingId}, kind {Kind}, correlation {CorrelationId}",
                    notification.EventId, notification.BookingId, notification.Kind, notification.CorrelationId);
            else
                logger.LogInformation("Duplicate {EventId} ignored, correlation {CorrelationId}",
                    notification.EventId, notification.CorrelationId);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, ct);
            return;
        }

        span?.SetStatus(ActivityStatusCode.Error, "notification_retry_exhausted");
        await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, ct);
    }
}
