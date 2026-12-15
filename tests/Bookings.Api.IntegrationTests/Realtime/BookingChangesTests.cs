using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Bookings.Api.IntegrationTests.Fixtures;
using Bookings.Api.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static Bookings.Api.IntegrationTests.Http.BookingHttpChecks;

namespace Bookings.Api.IntegrationTests.Realtime;

[Collection(BookingApiCollection.Name)]
public sealed class BookingChangesTests(ApiFixture factory)
{
    [Fact]
    public async Task Only_successful_writes_broadcast_the_booking_id()
    {
        using var client = factory.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct = timeout.Token;
        using var socket = await factory.Server.CreateWebSocketClient().ConnectAsync(
            new Uri("ws://localhost/api/hubs/bookings"), ct);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e").AsMemory(),
            WebSocketMessageType.Text, endOfMessage: true, ct);
        var handshake = await ReceiveAsync(socket, ct);
        Assert.Single(handshake);
        Assert.Empty(handshake[0].EnumerateObject());

        var resource = "Live-" + Guid.NewGuid().ToString("N");
        var first = await CreateAsync(client, resource, Start, Start.AddHours(1));
        await AssertChangedAsync(socket, first.Id, ct);
        var second = await CreateAsync(client, resource, Start, Start.AddHours(1));
        await AssertChangedAsync(socket, second.Id, ct);

        using var confirmed = await client.PostAsync($"/api/bookings/{first.Id}/confirm", null, ct);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        await AssertChangedAsync(socket, first.Id, ct);

        using var conflict = await client.PostAsync($"/api/bookings/{second.Id}/confirm", null, ct);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        using var cancelled = await client.PostAsync($"/api/bookings/{first.Id}/cancel", null, ct);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        await AssertChangedAsync(socket, first.Id, ct);

        using var invalid = await client.PostAsync($"/api/bookings/{first.Id}/cancel", null, ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);

        using var confirmedSecond = await client.PostAsync($"/api/bookings/{second.Id}/confirm", null, ct);
        Assert.Equal(HttpStatusCode.OK, confirmedSecond.StatusCode);
        await AssertChangedAsync(socket, second.Id, ct);
    }

    [Fact]
    public async Task A_failed_live_hint_does_not_change_the_committed_http_result()
    {
        using var isolated = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<HubLifetimeManager<BookingsHub>, FailingBookingHubLifetimeManager>()));
        using var client = isolated.CreateClient();
        var booking = await CreateAsync(client, "LiveFailure-" + Guid.NewGuid().ToString("N"), Start, Start.AddHours(1));
        using var confirmation = await client.PostAsync($"/api/bookings/{booking.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        Assert.Equal("Confirmed", (await GetAsync(client, booking.Id)).Status);
        var transport = Assert.IsType<FailingBookingHubLifetimeManager>(
            isolated.Services.GetRequiredService<HubLifetimeManager<BookingsHub>>());
        Assert.Equal(2, transport.Attempts);
    }

    private static async Task AssertChangedAsync(WebSocket socket, Guid id, CancellationToken ct)
    {
        while (true)
        {
            var messages = await ReceiveAsync(socket, ct);
            var invocations = messages.Where(x => x.GetProperty("type").GetInt32() != 6).ToArray();
            if (invocations.Length == 0)
                continue;
            var invocation = Assert.Single(invocations);
            Assert.Equal(1, invocation.GetProperty("type").GetInt32());
            Assert.Equal("BookingChanged", invocation.GetProperty("target").GetString());
            Assert.Equal(id.ToString("D"), Assert.Single(invocation.GetProperty("arguments").EnumerateArray()).GetString());
            return;
        }
    }

    private static async Task<JsonElement[]> ReceiveAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[1024];
        using var message = new MemoryStream();
        ValueWebSocketReceiveResult frame;
        do
        {
            frame = await socket.ReceiveAsync(buffer.AsMemory(), ct);
            Assert.Equal(WebSocketMessageType.Text, frame.MessageType);
            message.Write(buffer.AsSpan(0, frame.Count));
        }
        while (!frame.EndOfMessage);
        return Encoding.UTF8.GetString(message.ToArray()).Split('\u001e', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonSerializer.Deserialize<JsonElement>(line)).ToArray();
    }
}
