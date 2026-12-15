using System.Net.WebSockets;
using Bookings.Api.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Bookings.Api.IntegrationTests.Realtime;

[Collection(BookingApiCollection.Name)]
public sealed class BookingHubOriginTests(ApiFixture factory)
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("http://localhost:4321", true)]
    [InlineData("http://127.0.0.1:4321", true)]
    [InlineData("http://127.0.0.1:4322", false)]
    [InlineData("https://localhost:4321", false)]
    [InlineData("https://unapproved.example", false)]
    public async Task WebSocket_upgrade_respects_configured_ui_origin(string? origin, bool allowed)
    {
        using var isolated = factory.WithWebHostBuilder(builder => builder.UseSetting("Cors:Origin", "http://localhost:4321"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var client = isolated.Server.CreateWebSocketClient();
        if (origin is not null)
            client.ConfigureRequest = request => request.Headers.Origin = origin;

        var address = new Uri("ws://localhost/api/hubs/bookings");
        if (allowed)
        {
            using var socket = await client.ConnectAsync(address, timeout.Token);
            Assert.Equal(WebSocketState.Open, socket.State);
        }
        else
        {
            var rejection = await Assert.ThrowsAsync<InvalidOperationException>(() => client.ConnectAsync(address, timeout.Token));
            Assert.Contains("403", rejection.Message);
        }
    }
}
