using Bookings.Contracts;
using RabbitMQ.Client;

namespace Bookings.Messaging;

internal static class BookingTopology
{
    internal static async Task DeclareAsync(IChannel channel, CancellationToken ct)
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
