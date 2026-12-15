using System.Diagnostics;
using System.Net;
using Bookings.Api.IntegrationTests.Fixtures;
using Bookings.Contracts;
using Bookings.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static Bookings.Api.IntegrationTests.Http.BookingHttpChecks;

namespace Bookings.Api.IntegrationTests.Messaging;

[Collection(BookingApiCollection.Name)]
public sealed class OutboxTracingTests(ApiFixture factory)
{
    [Fact]
    public async Task Preserves_the_request_trace_in_the_outbox_and_continues_it_on_rabbitmq()
    {
        using var client = factory.CreateClient();
        await using var observer = await factory.ObserveAsync();
        var booking = await CreateAsync(client, "Trace-" + Guid.NewGuid().ToString("N"), Start, Start.AddHours(1));
        var traceId = ActivityTraceId.CreateRandom();
        var inboundSpanId = ActivitySpanId.CreateRandom();
        const string state = "demo=luckia";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{booking.Id}/confirm");
        request.Headers.Add("traceparent", $"00-{traceId}-{inboundSpanId}-01");
        request.Headers.Add("tracestate", state);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        var outbox = await db.Outbox.SingleAsync(item => item.BookingId == booking.Id && item.RoutingKey == BookingRoutes.Confirmed);
        Assert.True(ActivityContext.TryParse(outbox.TraceParent, outbox.TraceState, out var stored));
        Assert.Equal(traceId, stored.TraceId);
        Assert.NotEqual(inboundSpanId, stored.SpanId);
        Assert.Equal(state, outbox.TraceState);

        var delivery = await observer.WaitForAsync<BookingConfirmedV1>(BookingRoutes.Confirmed, booking.Id);
        Assert.Equal(outbox.EventId, delivery.Message.EventId);
        Assert.True(ActivityContext.TryParse(delivery.TraceParent, delivery.TraceState, out var publisher));
        Assert.Equal(stored.TraceId, publisher.TraceId);
        Assert.NotEqual(stored.SpanId, publisher.SpanId);
        Assert.Equal(state, delivery.TraceState);
    }
}
