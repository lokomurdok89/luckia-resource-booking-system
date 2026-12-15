using System.Text.Json;
using RabbitMQ.Client;

namespace Bookings.Api.IntegrationTests;

internal sealed class BrokerObserver(IConnection connection, IChannel channel, string queue) : IAsyncDisposable
{
    internal async Task<Published<T>> WaitForAsync<T>(string routingKey, Guid bookingId)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var seen = 0;
        try
        {
            while (true)
            {
                var delivery = await channel.BasicGetAsync(queue, autoAck: true, timeout.Token);
                if (delivery is not null)
                {
                    seen++;
                    using var json = JsonDocument.Parse(delivery.Body);
                    if (delivery.RoutingKey == routingKey && json.RootElement.GetProperty("bookingId").GetGuid() == bookingId)
                    {
                        var message = json.Deserialize<T>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                        return new Published<T>(message, delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId);
                    }
                }
                else
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100), timeout.Token);
                }
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"No {routingKey} observed for {bookingId} within 20 seconds ({seen} deliveries observed).");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }
}

internal sealed record Published<T>(T Message, string? MessageId, string? CorrelationId);
