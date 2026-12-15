using System.Net.Sockets;
using System.Text.Json;
using Bookings.Contracts;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Bookings.Notifications.Worker;

internal sealed class NotificationsConsumer(ConnectionFactory rabbit, NotificationStore store,
    IConfiguration configuration, ILogger<NotificationsConsumer> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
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
        await DeclareTopologyAsync(channel, ct);
        await channel.BasicQosAsync(0, 1, global: false, cancellationToken: ct);
        var receiver = new AsyncEventingBasicConsumer(channel);
        receiver.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await ProcessAsync(channel, delivery, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                // Disposing the channel returns any message whose acknowledgement did not reach the broker.
                logger.LogWarning("Delivery interrupted ({ErrorType}); recycling the channel.", e.GetType().Name);
                closed.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(BookingRoutes.Queue, autoAck: false, receiver, ct);
        await closed.Task.WaitAsync(ct);
    }

    private async Task ProcessAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        var notification = Parse(delivery.RoutingKey, delivery.Body.Span);
        if (notification is null)
        {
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

        await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, ct);
    }

    private static Notification? Parse(string routingKey, ReadOnlySpan<byte> body)
    {
        try
        {
            var parsed = routingKey switch
            {
                BookingRoutes.Confirmed when JsonSerializer.Deserialize<BookingConfirmedV1>(body, Json) is { } message =>
                    new Notification(message.EventId, message.BookingId, routingKey, message.CorrelationId),
                BookingRoutes.Cancelled when JsonSerializer.Deserialize<BookingCancelledV1>(body, Json) is { } message =>
                    new Notification(message.EventId, message.BookingId, routingKey, message.CorrelationId),
                _ => null
            };
            return parsed is { EventId: var id, BookingId: var booking, CorrelationId: { Length: > 0 and <= 100 } correlation }
                && id != Guid.Empty && booking != Guid.Empty
                && correlation.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':') ? parsed : null;
        }
        catch (JsonException)
        {
            return null;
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
